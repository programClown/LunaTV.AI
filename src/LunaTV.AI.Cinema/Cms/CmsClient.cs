using System.Net;
using System.Net.Http.Headers;
using LunaTV.AI.Cinema.Models;

namespace LunaTV.AI.Cinema.Cms;

/// <summary>对单个 CMS 源的 HTTP 访问。所有异常都交给上层汇总成「源失败」。</summary>
public sealed class CmsClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _ownHttp;

    public CmsClient(HttpClient? http = null)
    {
        _ownHttp = http is null;
        _http = http ?? new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(8)
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        if (!_http.DefaultRequestHeaders.Contains("User-Agent"))
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("LunaTV.AI", "1.0"));

        if (!_http.DefaultRequestHeaders.Contains("Accept"))
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<(IReadOnlyList<CinemaItem> Items, int PageCount)> SearchAsync(
        CinemaSource source, string keyword, int page, CancellationToken ct)
    {
        var json = await GetAsync(CmsQuery.Search(source.ApiUrl, keyword, page), ct).ConfigureAwait(false);
        return CmsParser.ParseList(json, source);
    }

    public async Task<CinemaDetail> DetailAsync(CinemaSource source, string vodId, CancellationToken ct)
    {
        var json = await GetAsync(CmsQuery.Detail(source.ApiUrl, vodId), ct).ConfigureAwait(false);
        return CmsParser.ParseDetail(json, source, vodId);
    }

    private async Task<string> GetAsync(string url, CancellationToken ct)
    {
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(body))
            throw new InvalidOperationException("响应为空");

        var trimmed = body.TrimStart();
        if (trimmed.Length == 0 || (trimmed[0] != '{' && trimmed[0] != '['))
            throw new InvalidOperationException("响应不是 JSON（源可能启用了人机校验）");

        return body;
    }

    public void Dispose()
    {
        if (_ownHttp) _http.Dispose();
    }
}
