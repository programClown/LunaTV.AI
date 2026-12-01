using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LunaTV.AI.Cinema.Models;
using LunaTV.AI.Cinema.Search;
using LunaTV.AI.Cinema.Services;
using LunaTV.AI.Models;
using LunaTV.AI.Services;
using LunaTV.AI.Storage;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.ViewModels;

/// <summary>设置面板里的一行片源。</summary>
public sealed class SourceRow
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string ApiUrl { get; init; }
    public bool IsAdult { get; init; }
    public bool Enabled { get; init; }

    public string DisplayName => IsAdult ? $"🔞 {Name}" : Name;

    public string StatusText => Enabled ? "已启用" : "已停用";

    public string ToggleText => Enabled ? "停用" : "启用";
}

/// <summary>详情页剧集列表里的一集。</summary>
public sealed partial class EpisodeItem : ObservableObject
{
    public required int Index { get; init; }
    public required string Name { get; init; }
    public required string Url { get; init; }

    /// <summary>是否为当前选中集，界面据此叠一层高亮。</summary>
    [ObservableProperty] private bool _isSelected;

    public string Caption => string.IsNullOrWhiteSpace(Name) ? $"第 {Index} 集" : Name;
}

public partial class MainViewModel : ObservableObject
{
    private readonly IAIService _aiService;
    private readonly IPlayerService _playerService;
    private readonly IHistoryStore _historyStore;
    private readonly IConfigStore _configStore;
    private readonly ICinemaLibrary _cinema;
    private readonly DownloadService _downloads;
    private readonly SpeechInputService _speech;

    public MainViewModel(
        IAIService aiService,
        IPlayerService playerService,
        IHistoryStore historyStore,
        IConfigStore configStore,
        ICinemaLibrary cinema,
        DownloadService downloads,
        DownloadsViewModel downloadsPage,
        SpeechInputService speech)
    {
        _aiService = aiService;
        _playerService = playerService;
        _historyStore = historyStore;
        _configStore = configStore;
        _cinema = cinema;
        _downloads = downloads;
        _speech = speech;

        Downloads = downloadsPage;

        Suggestions = new ObservableCollection<string>
        {
            "流浪地球",
            "谍战剧",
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
    [ObservableProperty] private string _sourceCaption = "片源加载中";
    [ObservableProperty] private string _settingsStatus = string.Empty;
    [ObservableProperty] private string _sourcesStatus = string.Empty;
    [ObservableProperty] private bool _isUpdatingSources;
    [ObservableProperty] private bool _isTestingAi;
    [ObservableProperty] private bool _hasMovies;
    [ObservableProperty] private bool _hasHistory;
    [ObservableProperty] private int _historyCount;
    [ObservableProperty] private string _currentHint = "输入片名，比如「流浪地球」，也可以直接说想看什么。";

    // ---------------- 结果分页 --------------
    /// <summary>每页的卡片数量，四列 × 四行。</summary>
    public const int PageSize = 16;

    private readonly List<Movie> _allMovies = new();

    [ObservableProperty] private int _pageIndex;
    [ObservableProperty] private int _pageCount = 1;
    [ObservableProperty] private int _totalMovies;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _hasNextPage;

    public string PageText => $"{PageIndex + 1} / {PageCount}";

    /// <summary>只有一页时不显示翻页条。</summary>
    public bool HasPages => PageCount > 1;

    // ---------------- 导航与外观 --------------
    /// <summary>当前页面：discover / detail / history / downloads / settings。页面都在主窗口里切，不弹新窗口。</summary>
    [ObservableProperty] private string _page = "discover";

    public bool IsDiscoverPage => Page == "discover";
    public bool IsDetailPage => Page == "detail";
    public bool IsHistoryPage => Page == "history";
    public bool IsDownloadsPage => Page == "downloads";
    public bool IsSettingsPage => Page == "settings";

    /// <summary>详情页也挂在「发现」这条线上，左侧导航保持高亮。</summary>
    public bool IsDiscoverActive => Page is "discover" or "detail";

    public bool IsDarkTheme => Config.Theme != "Light";

    public string ThemeLabel => IsDarkTheme ? "深色" : "浅色";

    public DownloadsViewModel Downloads { get; }

    partial void OnPageChanged(string value)
    {
        OnPropertyChanged(nameof(IsDiscoverPage));
        OnPropertyChanged(nameof(IsDetailPage));
        OnPropertyChanged(nameof(IsHistoryPage));
        OnPropertyChanged(nameof(IsDownloadsPage));
        OnPropertyChanged(nameof(IsSettingsPage));
        OnPropertyChanged(nameof(IsDiscoverActive));
    }

    [RelayCommand]
    private void Navigate(string page) => Page = page;

    [RelayCommand]
    private async Task ToggleThemeAsync()
    {
        Config.Theme = IsDarkTheme ? "Light" : "Dark";
        ApplyTheme();
        await _configStore.SaveAsync(Config);
    }

    /// <summary>切主题：把 Luna 配色令牌整体换成另一套，界面即时刷新。</summary>
    private void ApplyTheme() => LunaTV.AI.Theming.LunaPalette.Apply(IsDarkTheme);

    // ---------------- 语音输入 --------------
    [ObservableProperty] private bool _isListening;
    [ObservableProperty] private string _voiceHint = string.Empty;

    [RelayCommand]
    private async Task VoiceSearchAsync()
    {
        if (IsListening) return;

        if (!OperatingSystem.IsWindows())
        {
            VoiceHint = "语音输入仅支持 Windows。";
            AiMessage = VoiceHint;
            return;
        }

        if (!_speech.IsAvailable)
        {
            VoiceHint = "这台电脑没装语音识别组件（Windows 设置里安装「语音识别」语言包即可）。";
            AiMessage = VoiceHint;
            return;
        }

        IsListening = true;
        VoiceHint = string.Empty;

        try
        {
            var text = await _speech.ListenAsync(TimeSpan.FromSeconds(30));

            if (string.IsNullOrWhiteSpace(text))
            {
                VoiceHint = "没听到声音，已退出语音输入。";
                return;
            }

            VoiceHint = $"听到：{text}";
            SearchQuery = text;
            await SearchAsync();
        }
        finally
        {
            IsListening = false;
        }
    }

    public ObservableCollection<Movie> Movies { get; } = new();
    public ObservableCollection<HistoryItem> History { get; } = new();
    public ObservableCollection<string> Suggestions { get; }
    public ObservableCollection<SourceRow> Sources { get; } = new();

    /// <summary>侧栏版本号，直接读程序集版本，发版只改 Directory.Build.props。</summary>
    public static string VersionText { get; } =
        $"LunaTV.AI · v{(typeof(MainViewModel).Assembly.GetName().Version is { } v ? v.ToString(3) : "0.0.0")}";

    // ---------------- 生命周期 --------------
    public async Task InitializeAsync()
    {
        Config = await _configStore.LoadAsync();
        Config.PropertyChanged += (_, _) => RefreshDerived();
        ApplyTheme();
        RefreshDerived();

        await Downloads.InitializeAsync();

        await _cinema.EnsureLoadedAsync();
        RefreshSources();

        await LoadHistoryAsync();

        // 开屏先给一屏「最新上架」：只用最快的几个源、各抓一页，避免几十个源拖慢首屏。
        try
        {
            await RunSearchAsync(string.Empty, "最新上架", pages: 1, fast: true);
        }
        catch (Exception)
        {
            // 网络不通不该阻止进入界面。
        }
    }

    private void RefreshDerived()
    {
        AiStateText = Config.AiConfigured ? $"AI · {Config.AiModel}" : "AI · 本地模式";
        PlayerCaption = _playerService.Describe(Config);
        SourceCaption = $"{_cinema.Sources.Count(s => s.Enabled)} / {_cinema.Sources.Count} 个源";
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(ThemeLabel));
    }

    private void RefreshSources()
    {
        Sources.Clear();
        foreach (var source in _cinema.Sources.OrderByDescending(s => s.Enabled).ThenBy(s => s.Name))
        {
            Sources.Add(new SourceRow
            {
                Key = source.Key,
                Name = source.Name,
                ApiUrl = source.ApiUrl,
                IsAdult = source.IsAdult,
                Enabled = source.Enabled
            });
        }

        SourceCaption = $"{_cinema.Sources.Count(s => s.Enabled)} / {_cinema.Sources.Count} 个源";
    }

    // ---------------- 搜索 --------------
    [RelayCommand]
    private async Task SearchAsync()
    {
        var text = SearchQuery.Trim();
        IsBusy = true;
        AiMessage = text.Length == 0 ? "拉取最新片源…" : "Luna 正在理解你的需求…";

        try
        {
            var keyword = text;
            string? genre = null;

            if (text.Length > 0)
            {
                var intent = await _aiService.InterpretAsync(text, Config);
                AiMessage = intent.Reply;
                keyword = intent.Keyword;
                genre = intent.Genre;

                if (keyword.Length == 0 && intent.Genre is not null) keyword = intent.Genre;
            }

            await RunSearchAsync(keyword, BuildCaption(keyword), genre);

            if (text.Length > 0 && Config.AutoPlayOnAi && Movies.Count > 0)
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

    private static string BuildCaption(string keyword) =>
        keyword.Length == 0 ? "最新上架" : $"“{keyword}” 的搜索结果";

    [RelayCommand]
    private async Task UseSuggestionAsync(string suggestion)
    {
        SearchQuery = suggestion;
        await SearchAsync();
    }

    private async Task RunSearchAsync(string keyword, string caption, string? genre = null, int? pages = null, bool fast = false)
    {
        ResultCaption = caption;

        var options = new CinemaSearchOptions
        {
            AllowAdult = Config.AllowAdultContent,
            MaxPagesPerSource = pages ?? Math.Clamp(Config.SearchPagesPerSource, 1, 10),
            FilterIrrelevant = keyword.Length > 0,
            SourceKeys = fast
                ? _cinema.PreferredSources().Select(s => s.Key).ToList()
                : null
        };

        Movies.Clear();
        _allMovies.Clear();
        PageIndex = 0;
        UpdatePager();

        // 哪个源先返回就先上屏，不必等最慢的那个；当前页填满就不再往下追加。
        async Task ShowPartial(IReadOnlyList<CinemaItem> batch)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                foreach (var item in batch)
                {
                    if (_allMovies.Count >= 300) break;
                    if (!Accept(item, genre)) continue;
                    _allMovies.Add(MovieMapper.From(item));
                }

                AppendToCurrentPage();
            });
        }

        var result = await _cinema.SearchAsync(keyword, options, onPartial: ShowPartial);
        SourceCaption = $"{result.SuccessCount}/{result.QueryCount} 个源 · {result.Elapsed.TotalSeconds:0.0}s";

        if (HasMovies)
        {
            AiMessage = keyword.Length == 0
                ? $"最新上架 {TotalMovies} 部，点开就能看。"
                : $"找到 {TotalMovies} 部「{keyword}」相关的片子。";
            return;
        }

        AiMessage = result.Failures.Count > 0 && result.SuccessCount == 0
            ? $"片源都连不上：{result.Failures[0].SourceName} —— {result.Failures[0].Reason}"
            : keyword.Length == 0
                ? "片源暂时没返回内容，点「更新片源」换一批源试试。"
                : $"没有找到「{keyword}」，换个片名或到设置里更新片源。";
    }

    // ---------------- 分页 --------------
    /// <summary>把当前页还没上屏的部分补上，源一批批回来时不用整页重建。</summary>
    private void AppendToCurrentPage()
    {
        var start = PageIndex * PageSize;
        var end = Math.Min(_allMovies.Count, start + PageSize);

        for (var i = start + Movies.Count; i < end; i++)
            Movies.Add(_allMovies[i]);

        UpdatePager();
    }

    private void ShowPage(int index)
    {
        if (_allMovies.Count == 0) return;

        var target = Math.Clamp(index, 0, Math.Max(0, PageCount - 1));
        if (target != PageIndex) PageIndex = target;

        Movies.Clear();
        var start = PageIndex * PageSize;
        var end = Math.Min(_allMovies.Count, start + PageSize);
        for (var i = start; i < end; i++)
            Movies.Add(_allMovies[i]);

        UpdatePager();
    }

    private void UpdatePager()
    {
        PageCount = Math.Max(1, (int)Math.Ceiling(_allMovies.Count / (double)PageSize));
        TotalMovies = _allMovies.Count;
        HasMovies = _allMovies.Count > 0;
        HasPrevPage = PageIndex > 0;
        HasNextPage = PageIndex < PageCount - 1;
        OnPropertyChanged(nameof(PageText));
        OnPropertyChanged(nameof(HasPages));
    }

    [RelayCommand] private void NextPage() => ShowPage(PageIndex + 1);

    [RelayCommand] private void PrevPage() => ShowPage(PageIndex - 1);

    private static bool Accept(CinemaItem item, string? genre) =>
        genre is null
        || item.TypeName is null
        || item.TypeName.Contains(genre, StringComparison.OrdinalIgnoreCase);

    // ---------------- 影片详情 --------------
    [ObservableProperty] private Movie? _selectedMovie;
    [ObservableProperty] private EpisodeItem? _selectedEpisode;
    [ObservableProperty] private bool _isDetailLoading;
    [ObservableProperty] private string _detailStatus = string.Empty;

    public ObservableCollection<EpisodeItem> Episodes { get; } = new();

    partial void OnSelectedEpisodeChanged(EpisodeItem? oldValue, EpisodeItem? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    /// <summary>点卡片：把主界面切到这部片的详情页，顺便把线路拉回来。</summary>
    [RelayCommand]
    private async Task OpenDetailAsync(Movie? movie)
    {
        if (movie is null) return;

        SelectedMovie = movie;
        Episodes.Clear();
        SelectedEpisode = null;
        DetailStatus = "正在解析剧集…";
        IsDetailLoading = true;
        Page = "detail";

        try
        {
            var detail = await _cinema.ResolveAsync(movie.SourceKey, movie.VodId, Config.AllowAdultContent);
            MovieMapper.Apply(movie, detail);
            if (string.IsNullOrWhiteSpace(movie.Description)) movie.Description = "这个源没写简介。";

            for (var i = 0; i < detail.Episodes.Count; i++)
            {
                var episode = detail.Episodes[i];
                Episodes.Add(new EpisodeItem { Index = i + 1, Name = episode.Name, Url = episode.Url });
            }

            SelectedEpisode = Episodes.FirstOrDefault();
            DetailStatus = Episodes.Count > 1
                ? $"共 {Episodes.Count} 集 · 来自 {movie.Source}"
                : Episodes.Count == 1
                    ? $"正片 · 来自 {movie.Source}"
                    : "这个源没给出可播放地址。";
        }
        catch (Exception ex)
        {
            DetailStatus = $"剧集解析失败：{ex.Message}";
        }
        finally
        {
            IsDetailLoading = false;
        }
    }

    [RelayCommand]
    private void BackToDiscover()
    {
        Page = "discover";
        SelectedMovie = null;
        SelectedEpisode = null;
        Episodes.Clear();
    }

    [RelayCommand]
    private Task PlaySelectedEpisodeAsync() =>
        SelectedMovie is { } movie ? PlayEpisodeAsync(movie, SelectedEpisode ?? Episodes.FirstOrDefault()) : Task.CompletedTask;

    [RelayCommand]
    private void DownloadSelectedEpisode()
    {
        if (SelectedMovie is not { } movie) return;

        var episode = SelectedEpisode ?? Episodes.FirstOrDefault();
        if (episode is null)
        {
            AiMessage = "这部片还没有可下载的地址。";
            return;
        }

        var label = Episodes.Count > 1 ? $"{movie.Title} {episode.Caption}" : movie.Title;
        _downloads.Enqueue(label, movie.Source, episode.Url, Config);
        AiMessage = $"《{label}》已加入下载队列。";
        RefreshDownloadCaption();
        Page = "downloads";
    }

    /// <summary>播某一集：地址直接来自详情，不用再回源。</summary>
    private async Task PlayEpisodeAsync(Movie movie, EpisodeItem? episode)
    {
        if (episode is not null) movie.PlayUrl = episode.Url;

        if (string.IsNullOrWhiteSpace(movie.PlayUrl))
        {
            AiMessage = $"《{movie.Title}》这条线路没有可播放的地址。";
            return;
        }

        var saved = Config.SaveHistory ? await ResumePositionAsync(movie) : 0;
        var result = await _playerService.PlayAsync(movie, Config, saved);
        AiMessage = result.Message;
        if (!result.Ok) return;

        if (Config.SaveHistory) await TouchHistoryAsync(movie);
    }

    // ---------------- 下载 --------------

    [ObservableProperty] private string _downloadCaption = "下载中心";

    /// <summary>把搜索结果转成下载任务：先解析播放地址，再入队，最后切到下载页。</summary>
    [RelayCommand]
    private async Task DownloadMovieAsync(Movie movie)
    {
        if (movie is null) return;

        if (string.IsNullOrWhiteSpace(movie.PlayUrl))
        {
            IsBusy = true;
            AiMessage = $"正在解析《{movie.Title}》的下载地址…";
            try
            {
                var detail = await _cinema.ResolveAsync(movie.SourceKey, movie.VodId, Config.AllowAdultContent);
                MovieMapper.Apply(movie, detail);
            }
            catch (Exception ex)
            {
                AiMessage = $"拿不到下载地址：{ex.Message}";
                return;
            }
            finally
            {
                IsBusy = false;
            }
        }

        if (string.IsNullOrWhiteSpace(movie.PlayUrl))
        {
            AiMessage = $"《{movie.Title}》这条线路没有可下载的 m3u8。";
            return;
        }

        _downloads.Enqueue(movie.Title, movie.Source, movie.PlayUrl, Config);
        AiMessage = $"《{movie.Title}》已加入下载队列。";
        RefreshDownloadCaption();
        Page = "downloads";
    }

    private void RefreshDownloadCaption()
    {
        var active = _downloads.ActiveCount;
        DownloadCaption = active > 0 ? $"下载中心 · {active} 个任务下载中" : "下载中心";
    }

    // ---------------- 播放与历史 --------------
    [RelayCommand]
    private async Task PlayMovieAsync(Movie movie)
    {
        if (movie is null) return;

        if (string.IsNullOrWhiteSpace(movie.PlayUrl))
        {
            IsBusy = true;
            AiMessage = $"正在解析《{movie.Title}》的播放地址…";
            try
            {
                var detail = await _cinema.ResolveAsync(movie.SourceKey, movie.VodId, Config.AllowAdultContent);
                MovieMapper.Apply(movie, detail);
            }
            catch (Exception ex)
            {
                AiMessage = $"拿不到播放地址：{ex.Message}";
                return;
            }
            finally
            {
                IsBusy = false;
            }
        }

        if (string.IsNullOrWhiteSpace(movie.PlayUrl))
        {
            AiMessage = $"《{movie.Title}》这条线路没有可播放的 m3u8，换一个源试试。";
            return;
        }

        var saved = Config.SaveHistory ? await ResumePositionAsync(movie) : 0;
        var result = await _playerService.PlayAsync(movie, Config, saved);
        AiMessage = result.Message;
        if (!result.Ok) return;

        if (Config.SaveHistory) await TouchHistoryAsync(movie);
    }

    /// <summary>同一部片上次看到哪儿了，直接续上。</summary>
    private async Task<double> ResumePositionAsync(Movie movie)
    {
        var item = await _historyStore.GetAsync(movie.Id);
        if (item is null || item.Progress >= 0.98) return 0;
        return Math.Max(0, item.PositionSeconds);
    }

    private async Task TouchHistoryAsync(Movie movie)
    {
        var item = await _historyStore.GetAsync(movie.Id) ?? new HistoryItem { Id = movie.Id };

        item.Title = movie.Title;
        item.CoverUrl = movie.CoverUrl;
        item.PlayUrl = movie.PlayUrl;
        item.Year = movie.Year;
        item.Genre = movie.Genre;
        item.Source = movie.Source;
        item.IsAdult = movie.IsAdult;
        item.WatchedAt = DateTime.Now;

        await _historyStore.SaveAsync(item);
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task PlayHistoryAsync(HistoryItem item)
    {
        if (item is null) return;

        var movie = new Movie
        {
            Id = item.Id,
            Title = item.Title,
            CoverUrl = item.CoverUrl,
            PlayUrl = item.PlayUrl,
            Year = item.Year,
            Genre = item.Genre,
            Source = item.Source,
            IsAdult = item.IsAdult
        };

        var start = item.Progress >= 0.98 ? 0 : Math.Max(0, item.PositionSeconds);
        var result = await _playerService.PlayAsync(movie, Config, start);
        AiMessage = result.Message;
        if (!result.Ok) return;

        item.WatchedAt = DateTime.Now;
        await _historyStore.SaveAsync(item);
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task RemoveHistoryAsync(HistoryItem item)
    {
        if (item is null) return;

        await _historyStore.RemoveAsync(item.Id);
        History.Remove(item);
        HistoryCount = History.Count;
        HasHistory = History.Count > 0;
    }

    [RelayCommand]
    private async Task ClearHistoryAsync()
    {
        await _historyStore.ClearAsync();
        History.Clear();
        HistoryCount = 0;
        HasHistory = false;
        AiMessage = "历史记录已清空。";
    }

    private async Task LoadHistoryAsync()
    {
        var items = await _historyStore.LoadAsync();
        History.Clear();
        foreach (var item in items)
        {
            if (item.IsAdult && !Config.AllowAdultContent) continue;
            History.Add(item);
        }

        HistoryCount = History.Count;
        HasHistory = HistoryCount > 0;
    }

    // ---------------- 片源管理 ----------------
    [RelayCommand]
    private async Task UpdateSourcesAsync()
    {
        IsUpdatingSources = true;
        SourcesStatus = "正在拉取订阅清单…";
        try
        {
            var added = await _cinema.UpdateSourcesAsync(Config.SourceSubscriptionUrl, Config.AllowAdultContent);
            RefreshSources();
            SourcesStatus = added > 0
                ? $"已更新，新增 {added} 个源；当前可用 {_cinema.Sources.Count(s => s.Enabled)} 个。"
                : $"已更新，当前可用 {_cinema.Sources.Count(s => s.Enabled)} 个源。";
        }
        catch (Exception ex)
        {
            SourcesStatus = $"更新失败：{ex.Message}";
        }
        finally
        {
            IsUpdatingSources = false;
            RefreshDerived();
        }
    }

    [RelayCommand]
    private async Task ToggleSourceAsync(SourceRow row)
    {
        if (row is null) return;

        await _cinema.SetSourceEnabledAsync(row.Key, !row.Enabled);
        RefreshSources();
    }

    // ---------------- 设置 ----------------
    [RelayCommand] private void OpenSettings() => Page = "settings";

    [RelayCommand] private void CloseSettings() => Page = "discover";

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _configStore.SaveAsync(Config);
        ApplyTheme();
        RefreshDerived();
        SettingsStatus = "设置已保存。";
        AiMessage = "设置已保存，马上生效。";
        await LoadHistoryAsync();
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
            Process.Start(new ProcessStartInfo { FileName = StoragePaths.Root, UseShellExecute = true });
        }
        catch
        {
            // 打不开就算了。
        }
    }
}
