using System.Diagnostics;
using LunaTV.AI.Cinema.Cms;
using LunaTV.AI.Cinema.Models;
using LunaTV.AI.Cinema.Search;

namespace LunaTV.AI.Cinema.Services;

/// <summary>
/// 跨源聚合搜索：每个源并行抓第 1 页读 <c>pagecount</c>，再并行抓后续页；
/// 单源超时或失败只记一条失败原因，不影响其它源。
/// </summary>
public sealed class CinemaSearchService
{
    private readonly CmsClient _client;

    public CinemaSearchService(CmsClient client) => _client = client;

    public async Task<CinemaSearchResult> SearchAsync(
        IReadOnlyList<CinemaSource> sources,
        string keyword,
        CinemaSearchOptions options,
        CancellationToken ct = default,
        Func<IReadOnlyList<CinemaItem>, Task>? onPartial = null,
        Action<string, bool, TimeSpan?>? onSourceResult = null)
    {
        var started = Stopwatch.GetTimestamp();
        var trimmedKeyword = keyword?.Trim() ?? string.Empty;

        // 普通搜索与成人搜索是二选一：前者只在非成人源里搜，后者只搜 🔞 源。
        var targets = sources
            .Where(s => s.IsUsable && (options.AdultOnly ? s.IsAdult : (options.AllowAdult || !s.IsAdult)))
            .ToList();

        // 显式给了一组源（首屏快源 / 手动限定）就严格按这组来；空集合表示没有可搜的源。
        if (options.SourceKeys is { } keys)
            targets = targets.Where(s => keys.Any(k => k.Equals(s.Key, StringComparison.OrdinalIgnoreCase))).ToList();

        if (targets.Count == 0)
            return new CinemaSearchResult([], [], 0, 0, TimeSpan.Zero);

        var gate = new SemaphoreSlim(Math.Max(1, options.MaxConcurrency));
        var tasks = targets
            .Select(source => SearchSourceAsync(source, trimmedKeyword, options, gate, ct, onPartial, onSourceResult))
            .ToList();

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        var failures = results.SelectMany(r => r.Failures).ToList();

        var items = results.SelectMany(r => r.Items)
            .GroupBy(i => (i.SourceKey, i.VodId))
            .Select(g => g.First())
            .ToList();

        if (options.FilterIrrelevant && trimmedKeyword.Length > 0)
            items = items.Where(i => TitleMatcher.IsRelevant(i.Title, trimmedKeyword)).ToList();

        if (!options.AllowAdult && !options.AdultOnly)
            items = items.Where(i => !i.IsAdult).ToList();

        if (items.Count > options.MaxItems)
            items = items.Take(options.MaxItems).ToList();

        return new CinemaSearchResult(
            items,
            failures,
            targets.Count,
            targets.Count - failures.Count,
            Stopwatch.GetElapsedTime(started));
    }

    private async Task<CinemaSearchResult> SearchSourceAsync(
        CinemaSource source,
        string keyword,
        CinemaSearchOptions options,
        SemaphoreSlim gate,
        CancellationToken ct,
        Func<IReadOnlyList<CinemaItem>, Task>? onPartial,
        Action<string, bool, TimeSpan?>? onSourceResult)
    {
        await gate.WaitAsync(ct).ConfigureAwait(false);
        var started = Stopwatch.GetTimestamp();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(options.SourceTimeout);

            var (firstPage, pageCount) = await _client
                .SearchAsync(source, keyword, 1, timeout.Token)
                .ConfigureAwait(false);

            var items = new List<CinemaItem>(firstPage);
            var lastPage = Math.Min(Math.Max(pageCount, 1), Math.Max(options.MaxPagesPerSource, 1));

            if (lastPage > 1)
            {
                var pages = Enumerable.Range(2, lastPage - 1)
                    .Select(page => FetchPageAsync(source, keyword, page, timeout.Token));
                var extra = await Task.WhenAll(pages).ConfigureAwait(false);
                foreach (var pageItems in extra) items.AddRange(pageItems);
            }

            if (onPartial is not null && items.Count > 0)
            {
                var ready = options.FilterIrrelevant && keyword.Length > 0
                    ? items.Where(i => TitleMatcher.IsRelevant(i.Title, keyword)).ToList()
                    : items;

                if (ready.Count > 0) await onPartial(ready).ConfigureAwait(false);
            }

            onSourceResult?.Invoke(source.Key, true, Stopwatch.GetElapsedTime(started));
            return Success(source, items);
        }
        catch (Exception ex)
        {
            onSourceResult?.Invoke(source.Key, false, Stopwatch.GetElapsedTime(started));
            return Failure(source, Describe(ex, ct));
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IReadOnlyList<CinemaItem>> FetchPageAsync(
        CinemaSource source, string keyword, int page, CancellationToken ct)
    {
        try
        {
            var (items, _) = await _client.SearchAsync(source, keyword, page, ct).ConfigureAwait(false);
            return items;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // 单页失败只丢这一页。
            return [];
        }
    }

    private static CinemaSearchResult Success(CinemaSource source, IReadOnlyList<CinemaItem> items) =>
        new(items, [], 1, 1, TimeSpan.Zero);

    private static CinemaSearchResult Failure(CinemaSource source, string reason) =>
        new([], [new SourceFailure(source.Key, source.Name, reason)], 1, 0, TimeSpan.Zero);

    private static string Describe(Exception ex, CancellationToken ct) => ex switch
    {
        OperationCanceledException when !ct.IsCancellationRequested => "源响应超时",
        OperationCanceledException => "搜索已取消",
        HttpRequestException e => $"网络错误：{e.Message}",
        InvalidOperationException e => e.Message,
        _ => ex.Message
    };
}
