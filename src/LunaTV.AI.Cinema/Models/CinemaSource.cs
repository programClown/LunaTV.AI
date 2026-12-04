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

    // ---------- 健康度：搜索与探活共同维护，随 sources.json 一起落盘 ----------
    /// <summary>连续失败次数；成功一次即归零。</summary>
    public int FailStreak { get; set; }

    /// <summary>临时停用截止时间。到点后自动恢复，不需要用户再点开关。</summary>
    public DateTime? DisabledUntil { get; set; }

    public DateTime? LastCheckedAt { get; set; }

    /// <summary>最近一次成功探活的耗时（毫秒）。</summary>
    public int? LastLatencyMs { get; set; }

    public string? LastError { get; set; }

    [JsonIgnore]
    public string DisplayName => IsAdult ? $"🔞 {Name}" : Name;

    [JsonIgnore]
    public bool IsTemporarilyDisabled => DisabledUntil is { } until && until > DateTime.Now;

    [JsonIgnore]
    public bool IsHealthy => FailStreak == 0 && !IsTemporarilyDisabled;

    [JsonIgnore]
    public bool IsUsable =>
        Enabled
        && !IsTemporarilyDisabled
        && Uri.TryCreate(ApiUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>界面上的健康度说明，不参与持久化。</summary>
    [JsonIgnore]
    public string HealthText
    {
        get
        {
            if (IsTemporarilyDisabled)
            {
                var left = DisabledUntil!.Value - DateTime.Now;
                var span = left.TotalHours >= 1 ? $"{left.TotalHours:0.#} 小时" : $"{Math.Max(1, left.TotalMinutes):0} 分钟";
                return $"已暂停 · {span}后重试";
            }

            if (FailStreak > 0) return $"连续失败 {FailStreak} 次";
            if (LastLatencyMs is { } ms) return $"{ms} ms";
            return "未测试";
        }
    }

    /// <summary>搜索/探活成功：清掉失败计数与临时停用。</summary>
    public void RecordSuccess(TimeSpan elapsed)
    {
        FailStreak = 0;
        DisabledUntil = null;
        LastCheckedAt = DateTime.Now;
        LastLatencyMs = Math.Max(0, (int)elapsed.TotalMilliseconds);
        LastError = null;
    }

    /// <summary>
    /// 搜索/探活失败：连续失败到 3 次开始阶梯停用（30 分钟 → 24 小时 → 7 天），
    /// 避免每次搜索都去撞同一个已经挂掉的源。
    /// </summary>
    public void RecordFailure(string reason)
    {
        FailStreak++;
        LastCheckedAt = DateTime.Now;
        LastError = reason;

        if (FailStreak < 3) return;

        DisabledUntil = DateTime.Now + (FailStreak switch
        {
            < 5 => TimeSpan.FromMinutes(30),
            < 8 => TimeSpan.FromHours(24),
            _ => TimeSpan.FromDays(7)
        });
    }

    /// <summary>用户手动启用/恢复时清空健康度，让源立刻重新参与搜索。</summary>
    public void ResetHealth()
    {
        FailStreak = 0;
        DisabledUntil = null;
        LastError = null;
        LastCheckedAt = null;
        LastLatencyMs = null;
    }

    /// <summary>由接口地址推导稳定 Key，保证同一源多次订阅得到同一条记录。</summary>
    public static string KeyFor(string apiUrl) =>
        Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri)
            ? uri.Host.ToLowerInvariant() + uri.AbsolutePath.ToLowerInvariant()
            : apiUrl.Trim().ToLowerInvariant();

    public CinemaSource Clone() => (CinemaSource)MemberwiseClone();
}
