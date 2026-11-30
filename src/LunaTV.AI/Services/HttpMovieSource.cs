using System.Net.Http.Headers;
using System.Text.Json;
using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

/// <summary>
/// 自定义 HTTP 影片源。所有可变部分都来自配置：根地址、路径模板、结果数组路径、字段映射、可选请求头。
/// 因此只要你的后端返回 JSON，就能直接接进来，不需要改代码。
/// </summary>
public sealed class HttpMovieSource : IMovieSource
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    private readonly AppConfig _config;

    public HttpMovieSource(AppConfig config) => _config = config;

    public string DisplayName => $"API · {_config.MovieApiBaseUrl}";

    public async Task<IReadOnlyList<Movie>> SearchAsync(string keyword, CancellationToken ct = default)
    {
        var url = BuildUrl(keyword);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (!string.IsNullOrWhiteSpace(_config.MovieApiHeaderName))
            request.Headers.TryAddWithoutValidation(_config.MovieApiHeaderName, _config.MovieApiHeaderValue);

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"片源接口 HTTP {(int)response.StatusCode}：{Snippet(body)}");

        using var doc = JsonDocument.Parse(body);
        var array = ResolveArray(doc.RootElement);
        if (array is null) return [];

        var movies = new List<Movie>(array.Value.GetArrayLength());
        foreach (var item in array.Value.EnumerateArray())
        {
            ct.ThrowIfCancellationRequested();
            var movie = Map(item);
            if (movie is not null) movies.Add(movie);
        }
        return movies;
    }

    private string BuildUrl(string keyword)
    {
        var baseUrl = _config.MovieApiBaseUrl.TrimEnd('/');
        var path = string.IsNullOrWhiteSpace(_config.MovieSearchPath) ? "/" : _config.MovieSearchPath;
        path = path
            .Replace("{q}", Uri.EscapeDataString(keyword ?? string.Empty), StringComparison.Ordinal)
            .Replace("{page}", "1", StringComparison.Ordinal);
        if (!path.StartsWith('/')) path = "/" + path;
        return baseUrl + path;
    }

    private JsonElement? ResolveArray(JsonElement root)
    {
        var node = root;
        var path = (_config.MovieItemsPath ?? string.Empty).Trim();
        if (path.Length > 0)
        {
            foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(segment, out node))
                    return null;
            }
        }
        return node.ValueKind == JsonValueKind.Array ? node : null;
    }

    private Movie? Map(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;

        var title = ReadString(item, _config.FieldTitle);
        if (string.IsNullOrWhiteSpace(title)) return null;

        var playUrl = ReadString(item, _config.FieldUrl);
        var cover = ReadString(item, _config.FieldCover);
        var id = ReadString(item, _config.FieldId);

        return new Movie
        {
            Id = string.IsNullOrWhiteSpace(id) ? StableId(title + playUrl) : id,
            Title = title,
            Description = ReadString(item, _config.FieldDescription),
            CoverUrl = cover,
            PlayUrl = playUrl,
            Year = (int)ReadNumber(item, _config.FieldYear),
            Rating = ReadNumber(item, _config.FieldRating),
            Genre = ReadString(item, _config.FieldGenre),
            Director = ReadString(item, _config.FieldDirector),
            Source = "API"
        };
    }

    private static JsonElement? Resolve(JsonElement root, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var node = root;
        foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(segment, out node))
                return null;
        }
        return node;
    }

    private static string ReadString(JsonElement item, string field)
    {
        var node = Resolve(item, field);
        if (node is null) return string.Empty;
        var value = node.Value;
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return value.GetString() ?? string.Empty;
            case JsonValueKind.Array:
                return string.Join(" / ", value.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString()));
            case JsonValueKind.Object:
                // 封面这类字段常是对象：{"url": "..."} / {"src": "..."}
                foreach (var key in new[] { "url", "src", "large", "poster", "image" })
                {
                    if (value.TryGetProperty(key, out var inner) && inner.ValueKind == JsonValueKind.String)
                        return inner.GetString() ?? string.Empty;
                }
                return string.Empty;
            case JsonValueKind.Number:
                return value.ToString();
            default:
                return string.Empty;
        }
    }

    private static double ReadNumber(JsonElement item, string field)
    {
        var node = Resolve(item, field);
        if (node is null) return 0;
        var value = node.Value;
        if (value.ValueKind == JsonValueKind.Number) return value.GetDouble();
        if (value.ValueKind != JsonValueKind.String) return 0;
        var text = value.GetString() ?? string.Empty;
        var digits = new string(text.Where(c => char.IsDigit(c) || c == '.').ToArray());
        return double.TryParse(digits, out var parsed) ? parsed : 0;
    }

    private static string StableId(string seed)
    {
        var hash = 0;
        foreach (var c in seed) hash = (hash * 31 + c) & 0x7FFFFFFF;
        return "api-" + hash.ToString("X");
    }

    private static string Snippet(string body) =>
        body.Length <= 180 ? body : body[..180] + "…";
}
