using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Models;

/// <summary>
/// 应用配置，持久化到 %AppData%\LunaTV.AI\config.json。
/// 三块：AI（OpenAI 兼容）、影片源（自定义 API + 字段映射）、外部播放器。
/// </summary>
public partial class AppConfig : ObservableObject
{
    // ---------- AI（OpenAI 兼容接口） ----------
    [ObservableProperty] private string _aiBaseUrl = "https://api.deepseek.com/v1";
    [ObservableProperty] private string _aiApiKey = string.Empty;
    [ObservableProperty] private string _aiModel = "deepseek-chat";

    // ---------- 影片源（自定义 API） ----------
    /// <summary>接口根地址，例如 https://your-server/api</summary>
    [ObservableProperty] private string _movieApiBaseUrl = string.Empty;

    /// <summary>搜索路径模板，支持 {q} / {page} 占位符。</summary>
    [ObservableProperty] private string _movieSearchPath = "/search?query={q}&page={page}";

    /// <summary>结果数组的点路径，例如 results / data.list / data。</summary>
    [ObservableProperty] private string _movieItemsPath = "results";

    [ObservableProperty] private string _fieldId = "id";
    [ObservableProperty] private string _fieldTitle = "title";
    [ObservableProperty] private string _fieldCover = "cover";
    [ObservableProperty] private string _fieldUrl = "url";
    [ObservableProperty] private string _fieldYear = "year";
    [ObservableProperty] private string _fieldRating = "rating";
    [ObservableProperty] private string _fieldGenre = "genre";
    [ObservableProperty] private string _fieldDescription = "description";
    [ObservableProperty] private string _fieldDirector = "director";

    /// <summary>请求头名称（可选），用于携带自定义鉴权，例如 X-Api-Key。</summary>
    [ObservableProperty] private string _movieApiHeaderName = string.Empty;

    /// <summary>与上一个请求头配对的取值（可选）。</summary>
    [ObservableProperty] private string _movieApiHeaderValue = string.Empty;

    // ---------- 外部播放器 ----------
    /// <summary>播放器可执行文件完整路径；留空则用系统默认方式打开。</summary>
    [ObservableProperty] private string _playerPath = string.Empty;

    /// <summary>启动参数模板，支持 {url} 与 {title}。默认直接传地址。</summary>
    [ObservableProperty] private string _playerArgs = "\"{url}\"";

    // ---------- 行为 ----------
    /// <summary>在应用内播放器（内置 mpv）里播放；关闭则交给外部播放器。</summary>
    [ObservableProperty] private bool _useEmbeddedPlayer = true;

    [ObservableProperty] private bool _saveHistory = true;
    [ObservableProperty] private bool _autoPlayOnAi = false;
    [ObservableProperty] private bool _loadTrendingOnStart = true;

    // ---------- 派生状态（不持久化） ----------
    [JsonIgnore]
    public bool AiConfigured => !string.IsNullOrWhiteSpace(AiBaseUrl) && !string.IsNullOrWhiteSpace(AiApiKey);

    [JsonIgnore]
    public bool MovieSourceConfigured => !string.IsNullOrWhiteSpace(MovieApiBaseUrl);

    [JsonIgnore]
    public bool PlayerConfigured =>
        !string.IsNullOrWhiteSpace(PlayerPath) && File.Exists(PlayerPath);

    /// <summary>AI 状态文案，绑定到标题栏状态灯。</summary>
    [JsonIgnore]
    public string AiStateText => AiConfigured ? $"AI · {AiModel}" : "AI · 本地模式";
}
