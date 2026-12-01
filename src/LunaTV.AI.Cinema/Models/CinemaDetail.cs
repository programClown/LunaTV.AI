namespace LunaTV.AI.Cinema.Models;

/// <summary>一集（或一条线路）的播放信息。</summary>
public sealed record CinemaEpisode(string Name, string Url);

/// <summary>影片详情：CMS 的 <c>ac=videolist&amp;ids=</c> 返回。</summary>
public sealed record CinemaDetail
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
    public string? Content { get; init; }
    public string? Director { get; init; }
    public string? Actors { get; init; }
    public bool IsAdult { get; init; }

    /// <summary>解析出的线路，已按「优先含 .m3u8」排序。</summary>
    public IReadOnlyList<CinemaEpisode> Episodes { get; init; } = [];

    /// <summary>可以直接喂给播放器的地址；没有就返回 null。</summary>
    public string? PlayUrl => Episodes.FirstOrDefault()?.Url;
}
