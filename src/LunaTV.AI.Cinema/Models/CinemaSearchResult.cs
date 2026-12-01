namespace LunaTV.AI.Cinema.Models;

/// <summary>某个源在本次搜索里失败的原因，用于界面提示。</summary>
public sealed record SourceFailure(string SourceKey, string SourceName, string Reason);

/// <summary>聚合搜索结果。单个源失败不会影响其它源。</summary>
public sealed record CinemaSearchResult(
    IReadOnlyList<CinemaItem> Items,
    IReadOnlyList<SourceFailure> Failures,
    int QueryCount,
    int SuccessCount,
    TimeSpan Elapsed)
{
    public static readonly CinemaSearchResult Empty = new([], [], 0, 0, TimeSpan.Zero);
}
