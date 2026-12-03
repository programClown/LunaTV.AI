using System.Text.RegularExpressions;
using LunaTV.AI.Cinema.Models;
using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

/// <summary>远端片源条目与界面模型之间的转换。</summary>
public static class MovieMapper
{
    public static Movie From(CinemaItem item) => new()
    {
        Id = $"{item.SourceKey}:{item.VodId}",
        Title = item.Title,
        Description = item.Remarks ?? string.Empty,
        CoverUrl = item.CoverUrl ?? string.Empty,
        Year = ParseYear(item.Year),
        Genre = item.TypeName ?? string.Empty,
        Source = item.SourceName,
        SourceKey = item.SourceKey,
        VodId = item.VodId,
        IsAdult = item.IsAdult
    };

    /// <summary>详情回来后补齐简介、导演、演员、播放地址。</summary>
    public static void Apply(Movie movie, CinemaDetail detail)
    {
        if (!string.IsNullOrWhiteSpace(detail.Content)) movie.Description = PlainText(detail.Content!);
        if (!string.IsNullOrWhiteSpace(detail.Director)) movie.Director = detail.Director!;
        if (!string.IsNullOrWhiteSpace(detail.Actors)) movie.Actors = detail.Actors!;
        if (!string.IsNullOrWhiteSpace(detail.Area)) movie.Area = detail.Area!;
        if (!string.IsNullOrWhiteSpace(detail.TypeName)) movie.Genre = detail.TypeName!;

        var year = ParseYear(detail.Year);
        if (year > 0) movie.Year = year;

        if (!string.IsNullOrWhiteSpace(detail.CoverUrl)) movie.CoverUrl = detail.CoverUrl!;
        movie.PlayUrl = detail.PlayUrl ?? string.Empty;
    }

    /// <summary>片源简介里常带 HTML，这里压成纯文本，段落之间保留换行。</summary>
    private static string PlainText(string html)
    {
        var text = Regex.Replace(html, "<\\s*br\\s*/?\\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "</\\s*p\\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", string.Empty);
        // 片源里 &#39; / &mdash; 这类命名与数字实体都要还原，否则界面上会露出生码。
        text = System.Net.WebUtility.HtmlDecode(text).Replace('\u00a0', ' ');
        return string.Join("\n", text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static int ParseYear(string? text) =>
        int.TryParse(text, out var year) && year is > 1900 and < 2100 ? year : 0;
}
