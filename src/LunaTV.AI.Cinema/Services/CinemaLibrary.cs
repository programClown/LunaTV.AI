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

    private List<CinemaSource> _sources = [];
    private bool _loaded;
    private string? _subscriptionUrl;

    public CinemaLibrary(
        CinemaSearchService search,
        CinemaDetailService detail,
        CinemaCatalog catalog,
        CinemaSourceStore store)
    {
        _search = search;
        _detail = detail;
        _catalog = catalog;
        _store = store;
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
        _loaded = true;

        if (snapshot.Sources.Count == 0) await SaveAsync().ConfigureAwait(false);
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

        var incoming = await _catalog.FetchSubscriptionAsync(url, includeAdult, ct).ConfigureAwait(false);
        var before = _sources.Count(s => !s.IsCustom);

        _sources = [.. CinemaCatalog.Merge(_sources, incoming)];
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
        await SaveAsync().ConfigureAwait(false);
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
            IsCustom = true
        });

        await SaveAsync().ConfigureAwait(false);
        return true;
    }

    public async Task RemoveSourceAsync(string key)
    {
        var removed = _sources.RemoveAll(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (removed > 0) await SaveAsync().ConfigureAwait(false);
    }

    public Task<CinemaSearchResult> SearchAsync(
        string keyword,
        CinemaSearchOptions options,
        CancellationToken ct = default,
        Func<IReadOnlyList<CinemaItem>, Task>? onPartial = null) =>
        _search.SearchAsync(_sources, keyword, options, ct, onPartial);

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

    private Task SaveAsync()
    {
        _store.Save(new CinemaSourceStore.Snapshot(SourcesUpdatedAt, _subscriptionUrl, _sources));
        return Task.CompletedTask;
    }
}
