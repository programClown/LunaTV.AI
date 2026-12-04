using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Storage.Models;

/// <summary>
/// 应用配置，持久化到 <c>%AppData%\LunaTV.AI\config.json</c>。
/// 三块：AI（OpenAI 兼容）、片源订阅、播放器与行为开关。片源本身存在 sources.json。
/// </summary>
/// <remarks>
/// 属性写成 partial 形式：CommunityToolkit 的字段式生成器晚于 System.Text.Json 的源生成器运行，
/// 那样序列化只会得到 <c>{}</c>，配置存不下来。
/// </remarks>
public partial class AppConfig : ObservableObject
{
    public AppConfig()
    {
        AiBaseUrl = "https://api.deepseek.com/v1";
        AiApiKey = string.Empty;
        AiModel = "deepseek-chat";
        SourceSubscriptionUrl = string.Empty;
        SearchPagesPerSource = 3;

        MaxConcurrentDownloads = 5;
        DownloadDirectory = string.Empty;
        DownloadToolPath = string.Empty;
        Theme = "Dark";
        SaveHistory = true;
        AutoPlayNext = true;
        RecentSearches = new List<string>();
    }

    // ---------- AI（OpenAI 兼容接口） ----------
    [ObservableProperty] public partial string AiBaseUrl { get; set; }
    [ObservableProperty] public partial string AiApiKey { get; set; }
    [ObservableProperty] public partial string AiModel { get; set; }

    // ---------- 片源 ----------
    /// <summary>片源订阅地址，留空用内置默认地址。</summary>
    [ObservableProperty] public partial string SourceSubscriptionUrl { get; set; }

    /// <summary>是否允许成人源参与搜索；默认关闭，开启后才会请求这类源。</summary>
    [ObservableProperty] public partial bool AllowAdultContent { get; set; }

    /// <summary>每个源最多抓几页。</summary>
    [ObservableProperty] public partial int SearchPagesPerSource { get; set; }



    // ---------- 下载 ----------
    /// <summary>同时下载的任务数，1~5。</summary>
    [ObservableProperty] public partial int MaxConcurrentDownloads { get; set; }

    /// <summary>成品保存目录；留空用默认目录。</summary>
    [ObservableProperty] public partial string DownloadDirectory { get; set; }

    /// <summary>N_m3u8DL-RE 可执行文件路径；留空则自动在仓库的 tools\win64 里找。</summary>
    [ObservableProperty] public partial string DownloadToolPath { get; set; }

    // ---------- 外观 ----------
    /// <summary>主题：Dark / Light。</summary>
    [ObservableProperty] public partial string Theme { get; set; }

    // ---------- 行为 ----------
    /// <summary>详情页「用默认浏览器打开」开关：开启后点播放不在应用内播放，直接交给系统浏览器。</summary>
    [ObservableProperty] public partial bool OpenInBrowser { get; set; }

    [ObservableProperty] public partial bool SaveHistory { get; set; }

    [ObservableProperty] public partial bool AutoPlayOnAi { get; set; }

    /// <summary>当前集播完后自动切下一集。</summary>
    [ObservableProperty] public partial bool AutoPlayNext { get; set; }

    /// <summary>最近搜索词，最新的在前；只用于发现页的快捷入口。</summary>
    [ObservableProperty] public partial List<string> RecentSearches { get; set; }

    // ---------- 派生状态（不持久化） ----------
    [JsonIgnore]
    public bool AiConfigured => !string.IsNullOrWhiteSpace(AiBaseUrl) && !string.IsNullOrWhiteSpace(AiApiKey);



    /// <summary>AI 状态文案，绑定到标题栏状态灯。</summary>
    [JsonIgnore]
    public string AiStateText => AiConfigured ? $"AI · {AiModel}" : "AI · 本地模式";
}
