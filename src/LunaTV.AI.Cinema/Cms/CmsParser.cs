using System.Text.Json;
using System.Text.RegularExpressions;
using LunaTV.AI.Cinema.Models;

namespace LunaTV.AI.Cinema.Cms;

/// <summary>
/// 苹果 CMS 响应解析。列表项用 <c>vod_*</c> 字段；播放地址形如
/// <c>第01集$http://.../index.m3u8#第02集$http://...#...</c>，多条线路用 <c>$$$</c> 分隔。
/// </summary>
public static class CmsParser
{
    private static readonly Regex M3u8Pattern =
        new(@"https?://[^\s""'<>$#]+?\.m3u8[^\s""'<>$#]*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>解析搜索/列表响应；<c>list</c> 为 null 视为空结果而不是错误。</summary>
    public static (IReadOnlyList<CinemaItem> Items, int PageCount) ParseList(string json, CinemaSource source)
    {
        var items = new List<CinemaItem>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var pageCount = IntValue(root, "pagecount") ?? 1;

        if (root.TryGetProperty("list", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var node in list.EnumerateArray())
            {
                var vodId = Text(node, "vod_id");
                var title = Text(node, "vod_name");
                if (string.IsNullOrWhiteSpace(vodId) || string.IsNullOrWhiteSpace(title)) continue;

                var typeName = Text(node, "type_name");
                items.Add(new CinemaItem
                {
                    SourceKey = source.Key,
                    SourceName = source.Name,
                    VodId = vodId.Trim(),
                    Title = title.Trim(),
                    CoverUrl = NullableText(node, "vod_pic"),
                    TypeName = typeName,
                    Year = NullableText(node, "vod_year"),
                    Area = NullableText(node, "vod_area"),
                    Remarks = NullableText(node, "vod_remarks"),
                    IsAdult = AdultContent.IsAdultType(typeName)
                });
            }
        }

        return (items, pageCount);
    }

    /// <summary>解析详情响应。<c>vod_play_url</c> 里没有可用地址时，退回从简介里抓 .m3u8。</summary>
    public static CinemaDetail ParseDetail(string json, CinemaSource source, string vodId)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("list", out var list)
            && list.ValueKind == JsonValueKind.Array
            && list.GetArrayLength() > 0)
        {
            var node = list[0];
            var typeName = Text(node, "type_name");
            var episodes = ExtractEpisodes(NullableText(node, "vod_play_url"));

            if (episodes.Count == 0)
            {
                var content = NullableText(node, "vod_content");
                var fallback = FindM3u8(content);
                if (fallback.Count > 0)
                    episodes = [new CinemaEpisode("正片", fallback[0])];
            }

            return new CinemaDetail
            {
                SourceKey = source.Key,
                SourceName = source.Name,
                VodId = vodId,
                Title = Text(node, "vod_name") ?? vodId,
                CoverUrl = NullableText(node, "vod_pic"),
                TypeName = typeName,
                Year = NullableText(node, "vod_year"),
                Area = NullableText(node, "vod_area"),
                Remarks = NullableText(node, "vod_remarks"),
                Content = NullableText(node, "vod_content"),
                Director = NullableText(node, "vod_director"),
                Actors = NullableText(node, "vod_actor"),
                IsAdult = AdultContent.IsAdultType(typeName),
                Episodes = episodes
            };
        }

        throw new InvalidOperationException("详情为空：源没有返回该影片");
    }

    /// <summary>
    /// 从 <c>vod_play_url</c> 取出线路：优先含 .m3u8 的线路，否则第一条；
    /// 线路内部的 <c>名称$地址</c> 按顺序保留。
    /// </summary>
    public static IReadOnlyList<CinemaEpisode> ExtractEpisodes(string? playUrl)
    {
        if (string.IsNullOrWhiteSpace(playUrl)) return [];

        var lines = playUrl.Split("$$$", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var chosen = lines.FirstOrDefault(l => l.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                     ?? lines.FirstOrDefault();

        if (chosen is null) return [];

        var episodes = new List<CinemaEpisode>();
        foreach (var segment in chosen.Split('#', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var (name, url) = SplitSegment(segment);
            if (url is null) continue;
            episodes.Add(new CinemaEpisode(name ?? $"第{episodes.Count + 1}集", url));
        }

        return episodes;
    }

    private static (string? Name, string? Url) SplitSegment(string segment)
    {
        var index = segment.IndexOf('$', StringComparison.Ordinal);
        var url = index >= 0 ? segment[(index + 1)..].Trim() : segment.Trim();
        if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return (null, null);

        var name = index > 0 ? segment[..index].Trim() : null;
        return (string.IsNullOrWhiteSpace(name) ? null : name, url);
    }

    /// <summary>从正文/HTML 里兜底抓出所有 .m3u8。</summary>
    public static IReadOnlyList<string> FindM3u8(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        return M3u8Pattern.Matches(text)
            .Select(m => m.Value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static string? Text(JsonElement node, string name)
    {
        if (!node.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            _ => null
        };
    }

    private static string? NullableText(JsonElement node, string name)
    {
        var text = Text(node, name);
        return string.IsNullOrWhiteSpace(text) || text == "0" ? null : text.Trim();
    }

    private static int? IntValue(JsonElement node, string name)
    {
        var text = Text(node, name);
        return int.TryParse(text, out var value) ? value : null;
    }
}
