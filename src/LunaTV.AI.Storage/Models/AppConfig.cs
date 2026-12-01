using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Storage.Models;

/// <summary>
/// 应用配置，持久化到 <c>%AppData%\LunaTV.AI\config.json</c>。
/// 三块：AI（OpenAI 兼容）、片源订阅、播放器与行为开关。片源本身存在 sources.json。
/// </summary>
public partial class AppConfig : ObservableObject
{
    // ---------- AI（OpenAI 兼容接口） ----------
    [ObservableProperty] private string _aiBaseUrl = "https://api.deepseek.com/v1";
    [ObservableProperty] private string _aiApiKey = string.Empty;
    [ObservableProperty] private string _aiModel = "deepseek-chat";

    // ---------- 片源 ----------
    /// <summary>片源订阅地址，留空用内置默认地址。</summary>
    [ObservableProperty] private string _sourceSubscriptionUrl = string.Empty;

    /// <summary>是否允许成人源参与搜索；默认关闭，开启后才会请求这类源。</summary>
    [ObservableProperty] private bool _allowAdultContent;

    /// <summary>每个源最多抓几页。</summary>
    [ObservableProperty] private int _searchPagesPerSource = 3;

    // ---------- 外部播放器 ----------
    /// <summary>播放器可执行文件完整路径；留空则用系统默认方式打开。</summary>
    [ObservableProperty] private string _playerPath = string.Empty;

    /// <summary>启动参数模板，支持 {url} 与 {title}。默认直接传地址。</summary>
    [ObservableProperty] private string _playerArgs = "\"{url}\"";

    // ---------- 下载 ----------
    /// <summary>同时下载的任务数，1~5。</summary>
    [ObservableProperty] private int _maxConcurrentDownloads = 5;

    /// <summary>成品保存目录；留空用默认目录。</summary>
    [ObservableProperty] private string _downloadDirectory = string.Empty;

    /// <summary>N_m3u8DL-RE 可执行文件路径；留空则自动在仓库的 tools\win64 里找。</summary>
    [ObservableProperty] private string _downloadToolPath = string.Empty;

    // ---------- 外观 ----------
    /// <summary>主题：Dark / Light。</summary>
    [ObservableProperty] private string _theme = "Dark";

    // ---------- 行为 ----------
    /// <summary>在应用内播放器（内置 mpv）里播放；关闭则交给外部播放器。</summary>
    [ObservableProperty] private bool _useEmbeddedPlayer = true;

    [ObservableProperty] private bool _saveHistory = true;
    [ObservableProperty] private bool _autoPlayOnAi;

    // ---------- 派生状态（不持久化） ----------
    [JsonIgnore]
    public bool AiConfigured => !string.IsNullOrWhiteSpace(AiBaseUrl) && !string.IsNullOrWhiteSpace(AiApiKey);

    [JsonIgnore]
    public bool PlayerConfigured => !string.IsNullOrWhiteSpace(PlayerPath) && File.Exists(PlayerPath);

    /// <summary>AI 状态文案，绑定到标题栏状态灯。</summary>
    [JsonIgnore]
    public string AiStateText => AiConfigured ? $"AI · {AiModel}" : "AI · 本地模式";
}
