namespace LunaTV.AI.Cinema.Models;

/// <summary>搜索结果里的一条影片，字段直接映射 CMS 的 <c>vod_*</c> 字段。</summary>
public sealed record CinemaItem
{
    public required string SourceKey { get; init; }
    public required string SourceName { get; init; }
    public required string VodId { get; init; }
    public required string Title { get; init; }

    public string? CoverUrl { get; init; }
    public string? TypeName { get; init; }
    public string? Year { get; init; }
    public string? Area { get; init; }
    public string? Remarks { get; init; }

    /// <summary>按 <see cref="TypeName"/> 判定的成人内容标记。</summary>
    public bool IsAdult { get; init; }

    public string DisplayYearArea =>
        string.Join(' ', new[] { Year, Area }.Where(s => !string.IsNullOrWhiteSpace(s)));
}
