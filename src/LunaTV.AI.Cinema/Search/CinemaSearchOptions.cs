namespace LunaTV.AI.Cinema.Search;

/// <summary>一次聚合搜索的策略参数。</summary>
public sealed class CinemaSearchOptions
{
    /// <summary>每个源最多抓几页（LibreTV 默认 5，这里默认 3，够用且不拖慢）。</summary>
    public int MaxPagesPerSource { get; init; } = 3;

    /// <summary>单个源的整体死线，超时只丢这一个源。</summary>
    public TimeSpan SourceTimeout { get; init; } = TimeSpan.FromSeconds(8);

    /// <summary>同时访问的源数量。</summary>
    public int MaxConcurrency { get; init; } = 8;

    /// <summary>只在指定的源里搜；null 表示全部启用源。</summary>
    public IReadOnlyCollection<string>? SourceKeys { get; init; }

    /// <summary>是否允许成人源参与搜索，默认关闭。</summary>
    public bool AllowAdult { get; init; }

    /// <summary>
    /// 只要成人片源：搜索范围限定在 🔞 源里，和「普通搜索」互斥。
    /// 为 false 时是否含成人由 <see cref="AllowAdult"/> 决定。
    /// </summary>
    public bool AdultOnly { get; init; }

    /// <summary>是否按标题相关性剔除无关条目，默认开启。</summary>
    public bool FilterIrrelevant { get; init; } = true;

    /// <summary>结果总量上限，防止几十个源撑爆界面。</summary>
    public int MaxItems { get; init; } = 300;
}
