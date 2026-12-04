using System.Diagnostics;
using LunaTV.AI.Cinema.Cms;
using LunaTV.AI.Cinema.Models;
using LunaTV.AI.Cinema.Search;

namespace LunaTV.AI.Cinema.Services;

/// <summary>对外唯一的入口：主程序只依赖这个接口，不关心 CMS 细节。</summary>
public interface ICinemaLibrary
{
    /// <summary>当前生效的源清单（含被停用的）。</summary>
    IReadOnlyList<CinemaSource> Sources { get; }

    /// <summary>最近一次更新订阅的时间。</summary>
    DateTime? SourcesUpdatedAt { get; }

    /// <summary>首次调用读本地文件；没有就写入内置源。</summary>
    Task EnsureLoadedAsync(CancellationToken ct = default);

    /// <summary>开屏「最新上架」用的快源：内置已验证源优先，不够再补普通源。</summary>
    IReadOnlyList<CinemaSource> PreferredSources(int count = 4);

    /// <summary>拉订阅清单并合并；返回新增的源数量。</summary>
    Task<int> UpdateSourcesAsync(string? subscriptionUrl, bool includeAdult, CancellationToken ct = default);

    /// <summary>启用/停用某个源并立即落盘。</summary>
    Task SetSourceEnabledAsync(string key, bool enabled);

    /// <summary>添加一个自定义源（默认启用）。</summary>
    Task<bool> AddSourceAsync(string name, string apiUrl, bool isAdult);

    Task RemoveSourceAsync(string key);

    /// <summary>探活单个源：拉一页最新列表，记录耗时与健康度。</summary>
    Task<SourceProbeResult> ProbeAsync(string key, CancellationToken ct = default);

    /// <summary>批量探活；<paramref name="keys"/> 为空表示全部启用的源。</summary>
    Task<IReadOnlyList<SourceProbeResult>> ProbeAllAsync(
        IEnumerable<string>? keys = null, CancellationToken ct = default);

    /// <summary>清掉某个源的失败计数与临时停用。</summary>
    Task ResetSourceHealthAsync(string key);

    Task<CinemaSearchResult> SearchAsync(
        string keyword,
        CinemaSearchOptions options,
        CancellationToken ct = default,
        Func<IReadOnlyList<CinemaItem>, Task>? onPartial = null);

    /// <summary>取详情并解析出播放地址。</summary>
    Task<CinemaDetail> ResolveAsync(CinemaItem item, bool allowAdult, CancellationToken ct = default);

    /// <summary>按源 Key + 影片 ID 取详情（历史续播时只需要这两个值）。</summary>
    Task<CinemaDetail> ResolveAsync(string sourceKey, string vodId, bool allowAdult, CancellationToken ct = default);

    CinemaSource? Find(string key);
}

public sealed class CinemaLibrary : ICinemaLibrary
{
    private readonly CinemaSearchService _search;
    private readonly CinemaDetailService _detail;
    private readonly CinemaCatalog _catalog;
    private readonly CinemaSourceStore _store;
    private readonly CmsClient _client;

    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private List<CinemaSource> _sources = [];
    private bool _loaded;
    private int _selectionVersion;
    private string? _subscriptionUrl;

    public CinemaLibrary(
        CinemaSearchService search,
        CinemaDetailService detail,
        CinemaCatalog catalog,
        CinemaSourceStore store,
        CmsClient client)
    {
        _search = search;
        _detail = detail;
        _catalog = catalog;
        _store = store;
        _client = client;
    }

    public IReadOnlyList<CinemaSource> Sources => _sources;

    public DateTime? SourcesUpdatedAt { get; private set; }

    public async Task EnsureLoadedAsync(CancellationToken ct = default)
    {
        if (_loaded) return;

        var snapshot = _store.Load();
        _sources = snapshot.Sources.Count > 0 ? snapshot.Sources : [.. CinemaCatalog.Builtin()];
        SourcesUpdatedAt = snapshot.SubscribedAt;
        _subscriptionUrl = snapshot.SubscriptionUrl;
        _selectionVersion = snapshot.SelectionVersion;
        _loaded = true;

        if (snapshot.Sources.Count == 0) await SaveAsync().ConfigureAwait(false);
        else if (_selectionVersion < 1 && await MigrateDefaultSelectionAsync().ConfigureAwait(false))
        {
            // 旧版本上来的清单：按「只开前四个非成人源」重排一次，之后交给开关。
        }
    }

    /// <summary>
    /// 一次性迁移：把已存在的清单整理成「默认只开前四个非成人源」，完成后打上版本号。
    /// </summary>
    private async Task<bool> MigrateDefaultSelectionAsync()
    {
        var picked = 0;
        foreach (var source in _sources)
        {
            var use = !source.IsAdult && picked < 4;
            if (use) picked++;
            source.Enabled = use;
        }

        _selectionVersion = 1;
        await SaveAsync().ConfigureAwait(false);
        return true;
    }

    public IReadOnlyList<CinemaSource> PreferredSources(int count = 4)
    {
        var builtinKeys = CinemaCatalog.Builtin().Select(s => s.Key).ToList();
        var usable = _sources.Where(s => s.IsUsable && !s.IsAdult).ToList();

        var preferred = usable.Where(s => builtinKeys.Contains(s.Key, StringComparer.OrdinalIgnoreCase)).ToList();
        preferred.AddRange(usable.Except(preferred));

        return preferred.Take(Math.Max(1, count)).ToList();
    }

    public async Task<int> UpdateSourcesAsync(
        string? subscriptionUrl, bool includeAdult, CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct).ConfigureAwait(false);

        var url = string.IsNullOrWhiteSpace(subscriptionUrl)
            ? CinemaCatalog.DefaultSubscriptionUrl
            : subscriptionUrl.Trim();

        var incoming = await _catalog.FetchSubscriptionAsync(url, includeAdult: true, ct).ConfigureAwait(false);
        var before = _sources.Count(s => !s.IsCustom);

        // 首次（含旧版本升级上来）把「全部源都在、只开前四个非成人源」这条规则落一次；
        // 之后新出现的源默认关闭，避免订阅里新增一堆源后搜索范围悄悄变大。
        var firstRun = _selectionVersion < 1;
        var known = firstRun
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : _sources.Select(s => s.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ApplyDefaultSelection(incoming, known, firstRun);
        _selectionVersion = 1;

        _sources = [.. CinemaCatalog.Merge(_sources, incoming, takeEnabled: firstRun)];
        SourcesUpdatedAt = DateTime.Now;
        _subscriptionUrl = url;
        await SaveAsync().ConfigureAwait(false);

        return Math.Max(0, _sources.Count(s => !s.IsCustom) - before);
    }

    public async Task SetSourceEnabledAsync(string key, bool enabled)
    {
        var source = Find(key);
        if (source is null || source.Enabled == enabled) return;

        source.Enabled = enabled;

        // 手动打开一个源就等于「我要再试一次」：清掉阶梯停用与失败计数。
        if (enabled) source.ResetHealth();

        await SaveAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// 首次导入的默认勾选：按清单顺序取前四个非成人源开启，其余（含全部成人源）默认关闭。
    /// 之后订阅里新增的源默认关闭，用户自己拨开即可。
    /// </summary>
    private static void ApplyDefaultSelection(
        IReadOnlyList<CinemaSource> incoming, HashSet<string> known, bool firstRun)
    {
        var picked = 0;
        foreach (var source in incoming)
        {
            if (known.Contains(source.Key)) continue;

            var use = firstRun && !source.IsAdult && picked < 4;
            if (use) picked++;
            source.Enabled = use;
        }
    }

    public async Task<bool> AddSourceAsync(string name, string apiUrl, bool isAdult)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);

        var key = CinemaSource.KeyFor(apiUrl);
        if (_sources.Any(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase))) return false;

        _sources.Add(new CinemaSource
        {
            Key = key,
            Name = string.IsNullOrWhiteSpace(name) ? key : name.Trim(),
            ApiUrl = apiUrl.Trim(),
            IsAdult = isAdult,
            IsCustom = true,
            Enabled = true
        });

        await SaveAsync().ConfigureAwait(false);
        return true;
    }

    public async Task RemoveSourceAsync(string key)
    {
        var removed = _sources.RemoveAll(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (removed > 0) await SaveAsync().ConfigureAwait(false);
    }

    public async Task<SourceProbeResult> ProbeAsync(string key, CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct).ConfigureAwait(false);

        var source = Find(key) ?? throw new InvalidOperationException($"源已移除：{key}");
        var started = Stopwatch.GetTimestamp();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));

            var (items, _) = await _client
                .SearchAsync(source, string.Empty, 1, timeout.Token)
                .ConfigureAwait(false);

            var elapsed = Stopwatch.GetElapsedTime(started);
            source.RecordSuccess(elapsed);
            await SaveAsync().ConfigureAwait(false);
            return new SourceProbeResult(source.Key, source.Name, true, items.Count, elapsed, null);
        }
        catch (Exception ex)
        {
            var elapsed = Stopwatch.GetElapsedTime(started);
            var reason = Describe(ex, ct);
            source.RecordFailure(reason);
            await SaveAsync().ConfigureAwait(false);
            return new SourceProbeResult(source.Key, source.Name, false, 0, elapsed, reason);
        }
    }

    public async Task<IReadOnlyList<SourceProbeResult>> ProbeAllAsync(
        IEnumerable<string>? keys = null, CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct).ConfigureAwait(false);

        var wanted = keys?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = _sources
            .Where(s => s.Enabled && (wanted is null || wanted.Contains(s.Key)))
            .ToList();

        var gate = new SemaphoreSlim(4);
        var tasks = targets.Select(async source =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try { return await ProbeAsync(source.Key, ct).ConfigureAwait(false); }
            finally { gate.Release(); }
        });

        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    public async Task ResetSourceHealthAsync(string key)
    {
        var source = Find(key);
        if (source is null) return;

        source.ResetHealth();
        await SaveAsync().ConfigureAwait(false);
    }

    public async Task<CinemaSearchResult> SearchAsync(
        string keyword,
        CinemaSearchOptions options,
        CancellationToken ct = default,
        Func<IReadOnlyList<CinemaItem>, Task>? onPartial = null)
    {
        var result = await _search.SearchAsync(
            _sources,
            keyword,
            options,
            ct,
            onPartial,
            (sourceKey, ok, elapsed) =>
            {
                var source = Find(sourceKey);
                if (source is null) return;

                if (ok) source.RecordSuccess(elapsed ?? TimeSpan.Zero);
                else source.RecordFailure("搜索失败");
            }).ConfigureAwait(false);

        // 把失败原因补回健康记录，界面上可以直接显示「超时 / 403 / 不是 JSON」。
        foreach (var failure in result.Failures)
        {
            var source = Find(failure.SourceKey);
            if (source is not null) source.LastError = failure.Reason;
        }

        await SaveAsync().ConfigureAwait(false);
        return result;
    }

    public Task<CinemaDetail> ResolveAsync(CinemaItem item, bool allowAdult, CancellationToken ct = default) =>
        ResolveAsync(item.SourceKey, item.VodId, allowAdult, ct);

    public Task<CinemaDetail> ResolveAsync(
        string sourceKey, string vodId, bool allowAdult, CancellationToken ct = default)
    {
        var source = Find(sourceKey)
                     ?? throw new InvalidOperationException($"源已移除：{sourceKey}");

        return _detail.ResolveAsync(source, vodId, allowAdult, ct);
    }

    public CinemaSource? Find(string key) =>
        _sources.FirstOrDefault(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    private async Task SaveAsync()
    {
        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            _store.Save(new CinemaSourceStore.Snapshot(
                SourcesUpdatedAt, _subscriptionUrl, _sources, _selectionVersion));
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private static string Describe(Exception ex, CancellationToken ct) => ex switch
    {
        OperationCanceledException when !ct.IsCancellationRequested => "源响应超时",
        OperationCanceledException => "已取消",
        HttpRequestException e => $"网络错误：{e.Message}",
        InvalidOperationException e => e.Message,
        _ => ex.Message
    };
}
