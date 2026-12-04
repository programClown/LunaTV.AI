using LunaTV.AI.Cinema.Cms;
using LunaTV.AI.Cinema.Models;

namespace LunaTV.AI.Cinema.Services;

/// <summary>把「某个源 + 影片 ID」变成可播放地址。</summary>
public sealed class CinemaDetailService
{
    private readonly CmsClient _client;

    public CinemaDetailService(CmsClient client) => _client = client;

    /// <summary>取详情；成人源的详情只在允许时才请求。</summary>
    public async Task<CinemaDetail> ResolveAsync(
        CinemaSource source, string vodId, bool allowAdult, CancellationToken ct = default)
    {
        if (source.IsAdult && !allowAdult)
            throw new InvalidOperationException("该来源属于成人内容，已按设置隐藏");

        var detail = await _client.DetailAsync(source, vodId, ct).ConfigureAwait(false);

        // 源没标成人，但这条影片的 type_name 命中了成人分类：普通模式下同样不放行。
        if (detail.IsAdult && !allowAdult)
            throw new InvalidOperationException("该影片属于成人内容，已按设置隐藏");

        return detail;
    }

    /// <summary>从搜索结果直接定位到源对象；找不到返回 null。</summary>
    public static CinemaSource? FindSource(IEnumerable<CinemaSource> sources, string sourceKey) =>
        sources.FirstOrDefault(s => string.Equals(s.Key, sourceKey, StringComparison.OrdinalIgnoreCase));
}
