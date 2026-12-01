using System.Text.Json.Serialization;

namespace LunaTV.AI.Cinema.Models;

/// <summary>
/// 一个苹果 CMS（MacCMS v10）风格的资源站，形如 <c>https://host/api.php/provide/vod</c>。
/// <para>
/// <see cref="IsAdult"/> 是内容分级标记：带标记的源只在用户显式开启成人内容后参与搜索，
/// 平时连请求都不会发出。
/// </para>
/// </summary>
public sealed class CinemaSource
{
    /// <summary>稳定标识，取自主机名，用于去重与配置持久化。</summary>
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>CMS 接口地址，查询参数由 <see cref="Cms.CmsQuery"/> 追加。</summary>
    public string ApiUrl { get; set; } = string.Empty;

    /// <summary>站点的网页地址，仅用于展示，可为空。</summary>
    public string? DetailUrl { get; set; }

    /// <summary>是否属于成人内容源。</summary>
    public bool IsAdult { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>用户手动添加的源，更新订阅时不会被清掉。</summary>
    public bool IsCustom { get; set; }

    [JsonIgnore]
    public string DisplayName => IsAdult ? $"🔞 {Name}" : Name;

    [JsonIgnore]
    public bool IsUsable =>
        Enabled
        && Uri.TryCreate(ApiUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>由接口地址推导稳定 Key，保证同一源多次订阅得到同一条记录。</summary>
    public static string KeyFor(string apiUrl) =>
        Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri)
            ? uri.Host.ToLowerInvariant() + uri.AbsolutePath.ToLowerInvariant()
            : apiUrl.Trim().ToLowerInvariant();

    public CinemaSource Clone() => (CinemaSource)MemberwiseClone();
}
