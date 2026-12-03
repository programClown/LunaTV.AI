using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LunaTV.AI.Services;
using LunaTV.AI.Storage;
using LunaTV.AI.Storage.Models;
using TKCode.Arc;

namespace LunaTV.AI.ViewModels;

/// <summary>下载列表里的一行。</summary>
public sealed partial class DownloadRow : ObservableObject
{
    private static readonly IBrush RunningBrush = new SolidColorBrush(Color.Parse("#8B7BFF"));
    private static readonly IBrush QueuedBrush = new SolidColorBrush(Color.Parse("#6E6E80"));
    private static readonly IBrush DoneBrush = new SolidColorBrush(Color.Parse("#3ED598"));
    private static readonly IBrush FailBrush = new SolidColorBrush(Color.Parse("#FF7A88"));

    private readonly DownloadJob _job;

    public DownloadRow(DownloadJob job)
    {
        _job = job;
        Refresh();
    }

    public string Id => _job.Id;

    public string PlayUrl => _job.PlayUrl;

    public string OutputPath => _job.OutputPath;

    public string SaveDirectory => _job.SaveDirectory;

    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _caption = string.Empty;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private string _detailText = string.Empty;
    [ObservableProperty] private string _percentText = string.Empty;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private IBrush _statusBrush = QueuedBrush;
    [ObservableProperty] private BadgeTone _statusTone = BadgeTone.Neutral;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _canRetry;
    [ObservableProperty] private bool _canOpen;

    public void Refresh()
    {
        Title = _job.Title;
        Caption = _job.Error.Length > 0
            ? $"{_job.Source} · {_job.Error}"
            : $"{_job.Source} · {_job.PlayUrl}";

        StatusText = _job.Status switch
        {
            DownloadStatus.Queued => "排队中",
            DownloadStatus.Running => "下载中",
            DownloadStatus.Completed => "已完成",
            DownloadStatus.Failed => "失败",
            _ => "已取消"
        };

        StatusBrush = _job.Status switch
        {
            DownloadStatus.Running => RunningBrush,
            DownloadStatus.Completed => DoneBrush,
            DownloadStatus.Failed => FailBrush,
            DownloadStatus.Canceled => FailBrush,
            _ => QueuedBrush
        };

        StatusTone = _job.Status switch
        {
            DownloadStatus.Running => BadgeTone.Info,
            DownloadStatus.Completed => BadgeTone.Success,
            DownloadStatus.Failed or DownloadStatus.Canceled => BadgeTone.Danger,
            _ => BadgeTone.Neutral
        };

        Progress = _job.Progress * 100;
        PercentText = $"{_job.Progress * 100:0.#}%";
        DetailText = BuildDetail();
        IsBusy = _job.Status == DownloadStatus.Running;
        CanRetry = _job.Status is DownloadStatus.Failed or DownloadStatus.Canceled;
        CanOpen = _job.Status == DownloadStatus.Completed;
    }

    private string BuildDetail()
    {
        if (_job.Status == DownloadStatus.Completed)
            return string.IsNullOrEmpty(_job.OutputPath) ? "已保存" : Path.GetFileName(_job.OutputPath);

        if (_job.Status == DownloadStatus.Running)
        {
            var parts = new List<string>();
            if (_job.DetailText.Length > 0) parts.Add(_job.DetailText);
            if (_job.SpeedText.Length > 0) parts.Add(_job.SpeedText);
            if (_job.TotalBytes > 0) parts.Add($"{Format(_job.DownloadedBytes)}/{Format(_job.TotalBytes)}");
            return string.Join(" · ", parts);
        }

        return _job.Status == DownloadStatus.Queued ? "等待空闲下载位" : string.Empty;
    }

    private static string Format(long bytes)
    {
        const double k = 1024;
        if (bytes >= k * k * k) return $"{bytes / (k * k * k):0.00}G";
        if (bytes >= k * k) return $"{bytes / (k * k):0.0}M";
        if (bytes >= k) return $"{bytes / k:0}K";
        return $"{bytes}B";
    }
}

/// <summary>下载中心的视图模型：手动加链接、队列操作、并发设置。</summary>
public sealed partial class DownloadsViewModel : ObservableObject
{
    private readonly DownloadService _service;
    private readonly IConfigStore _configStore;
    private AppConfig _config = new();
    private readonly DispatcherTimer _ticker;
    private bool _loading;
    private bool _initialized;
    private CancellationTokenSource _statusCts = new();

    public DownloadsViewModel(DownloadService service, IConfigStore configStore)
    {
        _service = service;
        _configStore = configStore;

        _ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _ticker.Tick += (_, _) => SyncRows();
    }

    public ObservableCollection<DownloadRow> Rows { get; } = [];

    public IReadOnlyList<int> ConcurrencyOptions { get; } = [1, 2, 3, 4, 5];

    [ObservableProperty] private string _newUrl = string.Empty;
    [ObservableProperty] private string _newTitle = string.Empty;
    [ObservableProperty] private string _saveDirectory = string.Empty;
    [ObservableProperty] private int _concurrency = 5;
    [ObservableProperty] private string _concurrencyText = "5";
    [ObservableProperty] private string _summary = string.Empty;
    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty] private bool _hasRows;

    public async Task InitializeAsync(AppConfig? shared = null)
    {
        if (_initialized) return;
        _initialized = true;

        _loading = true;

        // 与主界面共用同一个配置实例：各持一份副本时，任一侧保存都会把另一侧的改动覆盖掉。
        _config = shared ?? await _configStore.LoadAsync();
        _service.SetMaxConcurrency(_config.MaxConcurrentDownloads);
        Concurrency = _service.MaxConcurrency;
        ConcurrencyText = Concurrency.ToString();
        SaveDirectory = DownloadService.ResolveDirectory(_config);

        _loading = false;

        await _service.LoadAsync(_config);

        if (DownloadService.LocateTools(_config) is null)
            Status = "没找到 N_m3u8DL-RE.exe，请在设置里填写下载工具路径。";

        _service.Changed += OnServiceChanged;
        _ticker.Start();
        SyncRows();
    }

    /// <summary>外部（搜索结果）加任务时从这里进。</summary>
    public DownloadJob Enqueue(string title, string source, string url) =>
        _service.Enqueue(title, source, url, _config);

    /// <summary>底栏提示 3 秒后自动退场，别一直挂着过期消息。</summary>
    private void Flash(string text)
    {
        Status = text;

        _statusCts.Cancel();
        _statusCts = new CancellationTokenSource();
        var token = _statusCts.Token;

        _ = Task.Delay(3000, token).ContinueWith(
            _ =>
            {
                if (!token.IsCancellationRequested)
                    Dispatcher.UIThread.Post(() => Status = string.Empty);
            },
            TaskScheduler.Default);
    }

    public AppConfig Config => _config;

    /// <summary>换下载目录：对已在跑的任务不生效，只影响之后的任务。</summary>
    public async Task SetDirectoryAsync(string path)
    {
        _config.DownloadDirectory = path;
        SaveDirectory = path;
        await _configStore.SaveAsync(_config);
        Flash($"新任务将保存到 {path}");
    }

    [RelayCommand]
    private async Task StartManualAsync()
    {
        var url = NewUrl.Trim();
        if (url.Length == 0)
        {
            Status = "先粘贴一个 m3u8 / mp4 链接。";
            return;
        }

        if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            Status = "只认 http / https 开头的链接。";
            return;
        }

        _service.Enqueue(NewTitle, "手动链接", url, _config);
        NewUrl = string.Empty;
        NewTitle = string.Empty;
        Flash("已加入下载队列。");
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Cancel(string id) => _service.Cancel(id);

    [RelayCommand]
    private async Task RetryAsync(string id) => await _service.RetryAsync(id, _config);

    [RelayCommand]
    private void Open(string id) => _service.OpenFolder(id);

    [RelayCommand]
    private async Task RemoveAsync(string id) => await _service.RemoveAsync(id);

    [RelayCommand]
    private async Task ClearFinishedAsync()
    {
        await _service.ClearFinishedAsync();
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SaveConcurrencyAsync()
    {
        var value = int.TryParse(ConcurrencyText.Trim(), out var parsed) ? Math.Clamp(parsed, 1, 5) : _service.MaxConcurrency;

        Concurrency = value;
        ConcurrencyText = value.ToString();
        _config.MaxConcurrentDownloads = value;
        _service.SetMaxConcurrency(value);
        await _configStore.SaveAsync(_config);
        Flash($"同时下载上限已设为 {value}。");
    }

    /// <summary>给 Arc NumberField 用的桥接值（1–5）。</summary>
    public decimal ConcurrencyValue
    {
        get => Concurrency;
        set
        {
            var clamped = (int)Math.Clamp(value, 1, 5);
            if (ConcurrencyText != clamped.ToString(CultureInfo.InvariantCulture))
                ConcurrencyText = clamped.ToString(CultureInfo.InvariantCulture);
        }
    }

    partial void OnConcurrencyChanged(int value) => OnPropertyChanged(nameof(ConcurrencyValue));

    partial void OnConcurrencyTextChanged(string value)    {
        if (_loading) return;

        var text = value.Trim();
        if (text.Length == 0 || !int.TryParse(text, out var parsed)) return;

        var clamped = Math.Clamp(parsed, 1, 5);
        Concurrency = clamped;
        _config.MaxConcurrentDownloads = clamped;
        _service.SetMaxConcurrency(clamped);
        _ = _configStore.SaveAsync(_config);

        // 输出了 0 或 9 这种越界值时才把输入框纠回来，正常打字不打断。
        if (clamped != parsed) ConcurrencyText = clamped.ToString();
        Flash($"同时下载上限 {clamped} 个。");
    }

    private void OnServiceChanged(IReadOnlyList<DownloadJob> jobs)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => SyncRows());
            return;
        }

        SyncRows();
    }

    private void SyncRows()
    {
        var jobs = _service.Jobs;

        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (jobs.Any(j => j.Id == Rows[i].Id)) continue;
            Rows.RemoveAt(i);
        }

        for (var index = 0; index < jobs.Count; index++)
        {
            var job = jobs[index];
            var existing = Rows.FirstOrDefault(r => r.Id == job.Id);

            if (existing is null)
            {
                Rows.Insert(Math.Min(index, Rows.Count), new DownloadRow(job));
                continue;
            }

            existing.Refresh();
        }

        HasRows = Rows.Count > 0;

        var running = jobs.Count(j => j.Status == DownloadStatus.Running);
        var queued = jobs.Count(j => j.Status == DownloadStatus.Queued);
        var done = jobs.Count(j => j.Status == DownloadStatus.Completed);
        var failed = jobs.Count(j => j.Status == DownloadStatus.Failed);

        Summary = jobs.Count == 0
            ? "暂无任务"
            : $"进行中 {running} · 排队 {queued} · 已完成 {done} · 失败 {failed}";
    }
}
