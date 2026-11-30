using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LunaTV.AI.Models;
using LunaTV.AI.Services;

namespace LunaTV.AI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IAIService _aiService;
    private readonly MovieSourceFactory _sourceFactory;
    private readonly IPlayerService _playerService;
    private readonly IStorageService _storageService;

    public MainViewModel(
        IAIService aiService,
        MovieSourceFactory sourceFactory,
        IPlayerService playerService,
        IStorageService storageService)
    {
        _aiService = aiService;
        _sourceFactory = sourceFactory;
        _playerService = playerService;
        _storageService = storageService;
        Suggestions = new ObservableCollection<string>
        {
            "科幻片",
            "诺兰的片子",
            "轻松喜剧",
            "高分剧情片"
        };
    }

    // ---------------- 界面状态 --------------
    [ObservableProperty] private AppConfig _config = new();
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _aiMessage = "说一句话，我来帮你找片。";
    [ObservableProperty] private string _resultCaption = "热门推荐";
    [ObservableProperty] private string _aiStateText = "AI · 本地模式";
    [ObservableProperty] private string _playerCaption = "系统默认播放器";
    [ObservableProperty] private string _sourceCaption = "示例片单";
    [ObservableProperty] private string _settingsStatus = string.Empty;
    [ObservableProperty] private bool _isTestingAi;
    [ObservableProperty] private bool _showSettings;
    [ObservableProperty] private bool _hasMovies;
    [ObservableProperty] private bool _hasHistory;
    [ObservableProperty] private int _historyCount;
    [ObservableProperty] private string _currentHint = "直接说「找一部诺兰的科幻片」，或输入片名。";

    public ObservableCollection<Movie> Movies { get; } = new();
    public ObservableCollection<HistoryItem> History { get; } = new();
    public ObservableCollection<string> Suggestions { get; }

    // ---------------- 生命周期 --------------
    public async Task InitializeAsync()
    {
        Config = await _storageService.LoadConfigAsync();
        Config.PropertyChanged += (_, _) => RefreshDerived();
        RefreshDerived();
        await LoadHistoryAsync();

        if (Config.LoadTrendingOnStart)
            await RunSearchAsync(string.Empty, "热门推荐", useAi: false);
    }

    private void RefreshDerived()
    {
        AiStateText = Config.AiConfigured ? $"AI · {Config.AiModel}" : "AI · 本地模式";
        PlayerCaption = _playerService.Describe(Config);
        SourceCaption = Config.MovieSourceConfigured
            ? $"API 源 · {SafeHost(Config.MovieApiBaseUrl)}"
            : "示例片单";
    }

    private static string SafeHost(string url)
    {
        try { return new Uri(url).Host; }
        catch { return "未配置"; }
    }

    // ---------------- 搜索 --------------
    [RelayCommand]
    private async Task SearchAsync()
    {
        var text = SearchQuery.Trim();
        if (text.Length == 0)
        {
            await RunSearchAsync(string.Empty, "热门推荐", useAi: false);
            return;
        }

        IsBusy = true;
        AiMessage = "Luna 正在理解你的需求…";
        try
        {
            var intent = await _aiService.InterpretAsync(text, Config);
            AiMessage = intent.Reply;
            await RunSearchAsync(intent.Keyword, BuildCaption(intent), useAi: false, intent.Genre);

            // 关键词没命中但类型明确时，回退成按类型检索
            if (Movies.Count == 0 && intent.Genre is not null && intent.Keyword.Length > 0)
            {
                await RunSearchAsync(string.Empty, $"{intent.Genre}片", useAi: false, intent.Genre);
                if (Movies.Count > 0)
                    AiMessage = $"没找到「{intent.Keyword}」，先看看这些{intent.Genre}片。";
            }

            if (intent.AutoPlay && Movies.Count > 0)
                await PlayMovieAsync(Movies[0]);
        }
        catch (Exception ex)
        {
            AiMessage = $"出了点小问题：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string BuildCaption(AiIntent intent)
    {
        if (!string.IsNullOrWhiteSpace(intent.Keyword) && intent.Genre is not null)
            return $"“{intent.Keyword}” · {intent.Genre}";
        if (!string.IsNullOrWhiteSpace(intent.Keyword))
            return $"“{intent.Keyword}” 的结果";
        if (intent.Genre is not null)
            return $"{intent.Genre}片";
        return "为你挑选";
    }

    [RelayCommand]
    private async Task UseSuggestionAsync(string suggestion)
    {
        SearchQuery = suggestion;
        await SearchAsync();
    }

    private async Task RunSearchAsync(string keyword, string caption, bool useAi, string? genre = null)
    {
        IsBusy = true;
        ResultCaption = caption;
        try
        {
            var source = _sourceFactory.Create(Config);
            var results = await source.SearchAsync(keyword);

            Movies.Clear();
            foreach (var m in results)
            {
                if (genre is not null && !m.Genre.Contains(genre, StringComparison.OrdinalIgnoreCase))
                    continue;
                Movies.Add(m);
            }

            HasMovies = Movies.Count > 0;
            if (!HasMovies)
                AiMessage = keyword.Length == 0
                    ? "片库是空的。到「设置 · 影片源」接上你的 API 试试。"
                    : $"没有找到「{keyword}」相关的片子，换个说法或去设置里检查片源。";
            else if (keyword.Length == 0)
                AiMessage = $"今晚就从这些里挑一部吧，共 {Movies.Count} 部。";
        }
        catch (Exception ex)
        {
            Movies.Clear();
            HasMovies = false;
            AiMessage = $"片源请求失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------------- 播放与历史 --------------
    [RelayCommand]
    private async Task PlayMovieAsync(Movie movie)
    {
        if (movie is null) return;

        var result = await _playerService.PlayAsync(movie, Config);
        AiMessage = result.Message;
        if (!result.Ok) return;

        if (Config.SaveHistory)
        {
            History.Remove(History.FirstOrDefault(h => h.Id == movie.Id)!);
            History.Insert(0, new HistoryItem
            {
                Id = movie.Id,
                Title = movie.Title,
                CoverUrl = movie.CoverUrl,
                PlayUrl = movie.PlayUrl,
                Year = movie.Year,
                Genre = movie.Genre,
                WatchedAt = DateTime.Now
            });
            while (History.Count > 40) History.RemoveAt(History.Count - 1);
            await PersistHistoryAsync();
        }
    }

    [RelayCommand]
    private async Task PlayHistoryAsync(HistoryItem item)
    {
        if (item is null) return;

        var result = await _playerService.PlayAsync(new Movie
        {
            Id = item.Id,
            Title = item.Title,
            CoverUrl = item.CoverUrl,
            PlayUrl = item.PlayUrl,
            Year = item.Year,
            Genre = item.Genre
        }, Config, Math.Max(0, item.PositionSeconds));

        AiMessage = result.Message;
        if (!result.Ok) return;

        item.WatchedAt = DateTime.Now;
        History.Remove(item);
        History.Insert(0, item);
        await PersistHistoryAsync();
    }

    [RelayCommand]
    private async Task RemoveHistoryAsync(HistoryItem item)
    {
        if (item is not null && History.Remove(item))
            await PersistHistoryAsync();
    }

    [RelayCommand]
    private async Task ClearHistoryAsync()
    {
        History.Clear();
        await PersistHistoryAsync();
        AiMessage = "历史记录已清空。";
    }

    private async Task PersistHistoryAsync()
    {
        HistoryCount = History.Count;
        HasHistory = HistoryCount > 0;
        if (Config.SaveHistory)
            await _storageService.SaveHistoryAsync(History.ToList());
    }

    private async Task LoadHistoryAsync()
    {
        var items = await _storageService.LoadHistoryAsync();
        History.Clear();
        foreach (var h in items.OrderByDescending(x => x.WatchedAt))
            History.Add(h);
        HistoryCount = History.Count;
        HasHistory = HistoryCount > 0;
    }

    // ---------------- 设置 --------------
    [RelayCommand] private void OpenSettings() => ShowSettings = true;

    [RelayCommand]
    private async Task CloseSettingsAsync()
    {
        ShowSettings = false;
        SettingsStatus = string.Empty;
        Config = await _storageService.LoadConfigAsync();
        RefreshDerived();
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _storageService.SaveConfigAsync(Config);
        RefreshDerived();
        ShowSettings = false;
        AiMessage = "设置已保存，马上生效。";
    }

    [RelayCommand]
    private async Task TestAiAsync()
    {
        IsTestingAi = true;
        SettingsStatus = "正在连接…";
        try
        {
            SettingsStatus = await _aiService.PingAsync(Config);
        }
        catch (Exception ex)
        {
            SettingsStatus = $"连接失败：{ex.Message}";
        }
        finally
        {
            IsTestingAi = false;
        }
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LunaTV.AI"),
                UseShellExecute = true
            });
        }
        catch { /* 打不开就算了 */ }
    }
}
