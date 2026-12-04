using System.Net.Http.Json;
using System.Text.Json;
using LunaTV.AI.Cinema.Cms;
using LunaTV.AI.Cinema.Models;

namespace LunaTV.AI.Cinema.Services;

/// <summary>
/// 片源目录：内置几个已验证可用的公共 CMS 源，并支持从订阅地址批量拉取。
/// 只收录非成人源；订阅清单里带 🔞 标记的一律标记为成人并在默认设置下跳过。
/// </summary>
public sealed class CinemaCatalog
{
    /// <summary>默认订阅地址（LibreTV 同款社区维护的源清单）。</summary>
    public const string DefaultSubscriptionUrl = "https://pz.v88.qzz.io/?format=0&source=full";

    private readonly CmsClient _client;

    public CinemaCatalog(CmsClient client) => _client = client;

    /// <summary>开箱可用的源，都实测返回标准 CMS JSON。</summary>
    public static IReadOnlyList<CinemaSource> Builtin() =>
    [
        Source("爱奇艺资源", "https://iqiyizyapi.com/api.php/provide/vod"),
        Source("非凡资源", "https://api.ffzyapi.com/api.php/provide/vod"),
        Source("最大资源", "https://api.zuidapi.com/api.php/provide/vod"),
        Source("猫眼资源", "https://api.maoyanapi.top/api.php/provide/vod")
    ];

    /// <summary>
    /// 拉订阅清单。<paramref name="includeAdult"/> 决定是否把成人源也收进结果；
    /// 无论收不收，成人源都会被打上 <see cref="CinemaSource.IsAdult"/> 标记。
    /// </summary>
    public async Task<IReadOnlyList<CinemaSource>> FetchSubscriptionAsync(
        string url, bool includeAdult, CancellationToken ct = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        var payload = await http.GetStringAsync(url, ct).ConfigureAwait(false);
        return ParseSubscription(payload, includeAdult);
    }

    /// <summary>解析订阅 JSON：<c>{"api_site":{"host":{"name":..,"api":..}}}</c>。</summary>
    public static IReadOnlyList<CinemaSource> ParseSubscription(string json, bool includeAdult)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("api_site", out var site) || site.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("订阅内容格式不对：缺少 api_site");

        var sources = new List<CinemaSource>();
        foreach (var entry in site.EnumerateObject())
        {
            var name = ReadString(entry.Value, "name") ?? entry.Name;
            var api = ReadString(entry.Value, "api");
            if (string.IsNullOrWhiteSpace(api)) continue;
            if (!api.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;

            var isAdult = ReadBool(entry.Value, "isAdult")
                          ?? ReadBool(entry.Value, "adult")
                          ?? AdultContent.IsAdultSourceName(name);
            if (isAdult && !includeAdult) continue;

            sources.Add(new CinemaSource
            {
                Key = CinemaSource.KeyFor(api),
                Name = CleanName(name),
                ApiUrl = api.Trim(),
                DetailUrl = ReadString(entry.Value, "detail"),
                IsAdult = isAdult
            });
        }

        return sources;
    }

    /// <summary>
    /// 合并新订阅与已有源：保留自定义源；<paramref name="takeEnabled"/> 为真时连启用状态一起取订阅里的默认值
    /// （首次导入用），否则保留用户自己的开关。
    /// </summary>
    public static IReadOnlyList<CinemaSource> Merge(
        IEnumerable<CinemaSource> existing, IEnumerable<CinemaSource> incoming, bool takeEnabled = false)
    {
        var merged = new Dictionary<string, CinemaSource>(StringComparer.OrdinalIgnoreCase);

        foreach (var source in existing.Where(s => s.IsCustom))
            merged[source.Key] = source;

        foreach (var source in incoming)
        {
            if (merged.TryGetValue(source.Key, out var current))
            {
                current.Name = source.Name;
                current.ApiUrl = source.ApiUrl;
                current.DetailUrl = source.DetailUrl;
                current.IsAdult = source.IsAdult;
                if (takeEnabled) current.Enabled = source.Enabled;
            }
            else
            {
                merged[source.Key] = source;
            }
        }

        return merged.Values.OrderByDescending(s => s.Enabled).ThenBy(s => s.Name).ToList();
    }

    private static CinemaSource Source(string name, string api) => new()
    {
        Key = CinemaSource.KeyFor(api),
        Name = name,
        ApiUrl = api
    };

    /// <summary>去掉订阅清单里用于排版的 emoji、包裹的短横线与多余空白。</summary>
    private static string CleanName(string name)
    {
        var cleaned = new string(name.Where(c => !char.IsSurrogate(c) && !char.IsSymbol(c)).ToArray());
        cleaned = cleaned.Trim().Trim('-', '·', '|').Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? name.Trim() : cleaned;
    }

    private static string? ReadString(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool? ReadBool(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed) => parsed,
                _ => null
            }
            : null;
}
