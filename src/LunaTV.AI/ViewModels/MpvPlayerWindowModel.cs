using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HanumanInstitute.LibMpv;
using HanumanInstitute.LibMpv.Core;
using LunaTV.AI.Models;
using LunaTV.AI.Services;

namespace LunaTV.AI.ViewModels;

/// <summary>
/// 独立播放器的状态中枢：把 mpv 的播放状态、进度、音量收敛成可观察属性，
/// 并对外广播 <see cref="PlaybackSnapshot"/>，上层据此落库。
/// 视图（Views/PlayerView）只负责画，不碰 mpv。
/// </summary>
public partial class MpvPlayerWindowModel : ObservableObject, IDisposable
{
    private const double SeekStep = 10;

    private readonly DispatcherTimer _syncTimer;      // 200ms 把 mpv 线程缓存刷到 UI
    private readonly DispatcherTimer _snapshotTimer;  // 1s 广播一次快照

    private IPlaybackSink? _sink;
    private MpvContext? _hooked;
    private bool _loaded;
    private bool _loading;
    private bool _seeking;
    private bool _disposed;
    private string? _pendingUrl;
    private double _pendingStart;

    // 剧集队列：当前集播完后可自动切下一集
    private PlaybackQueue? _queue;
    private int _queueIndex;
    private bool _autoNext = true;

    // mpv 事件线程写入、UI 线程读取的缓存
    private double _cachedPosition;
    private double _cachedDuration;

    // 拖动/programmatic seek 之后的「等待缓冲」：直到 mpv 真的把播放头落到目标附近才收起提示
    private double _seekPendingTarget = double.NaN;
    private bool _seekPending;
    private DateTime _seekPendingUntil;
    private DateTime _seekPendingMinUntil;
    private DateTime _seekRetryAt = DateTime.MinValue;
    private int _seekRetries;

    private double _cachedVolume = 100;
    private bool _cachedPaused = true;
    private bool _cachedMuted;
    private bool _cachedPausedForCache;
    private double _cachedSpeed = 1;

    // 订阅句柄，换上下文时好脱钩
    private EventHandler? _onFileLoaded;
    private EventHandler<MpvEndFileEventArgs>? _onEndFile;
    private EventHandler<MpvValueChangedEventArgs<double, double>>? _onTimePos;
    private EventHandler<MpvValueChangedEventArgs<double, double>>? _onDuration;
    private EventHandler<MpvValueChangedEventArgs<double, double>>? _onVolume;
    private EventHandler<MpvValueChangedEventArgs<double, double>>? _onSpeed;
    private EventHandler<MpvValueChangedEventArgs<bool, bool>>? _onPause;
    private EventHandler<MpvValueChangedEventArgs<bool, bool>>? _onMute;
    private EventHandler<MpvValueChangedEventArgs<bool, bool>>? _onPausedForCache;

    /// <summary>状态快照（节流后）。</summary>
    public event EventHandler<PlaybackSnapshot>? StateChanged;

    /// <summary>播放自然结束。</summary>
    public event EventHandler<PlaybackSnapshot>? Completed;

    public MpvPlayerWindowModel()
    {
        _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _syncTimer.Tick += (_, _) => SyncFromCache();

        _snapshotTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _snapshotTimer.Tick += (_, _) =>
        {
            if (_loaded) Emit();
        };
        _snapshotTimer.Start();

        // MpvView 初始化会先建好再重建一次渲染器，等上下文稳定后再加载
        _loadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _loadTimer.Tick += (_, _) => OnLoadTick();
    }

    private readonly DispatcherTimer _loadTimer;
    private DateTime _loadStartedAt;
    private int _loadAttempts;
    private MpvContext? _loadingContext;

    // 网络片源（尤其 HLS）首次打开可能好几秒，但不能无限等：超时后给出可重试的提示。
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(45);

    private void ScheduleLoad()
    {
        if (_pendingUrl is null) return;
        if (!_loadTimer.IsEnabled) _loadTimer.Start();
    }

    private void OnLoadTick()
    {
        if (_loaded || _pendingUrl is null)
        {
            _loadTimer.Stop();
            return;
        }

        if (_loadAttempts >= 8)
        {
            _loadTimer.Stop();
            _loading = false;
            IsBuffering = false;
            ErrorMessage = "播放器初始化失败，请重试";
            return;
        }

        if (_loading)
        {
            // 只要还是同一个 mpv 上下文，就耐心等它自己出结果：
            // 网络源（尤其 HLS 要先拉 AES key）首次打开可能好几秒，
            // 中途再补一发 loadfile 会把正在进行的握手打断（表现为 tls: Unknown error）。
            // 只有上下文被 MpvView 重建了，才需要重来。
            if (Mpv is { } ctx && ReferenceEquals(_loadingContext, ctx))
            {
                if (DateTime.Now - _loadStartedAt <= LoadTimeout) return;

                // 卡死的片源（域名不通 / 握手挂住）不能一直转圈：超时后停掉这一路，
                // 让用户重试或换源；mpv 之后再补发的 FileLoaded 也不会再抢状态。
                _loadTimer.Stop();
                _loading = false;
                _loadingContext = null;
                IsBuffering = false;
                ErrorMessage = "片源加载超时，请重试或换一个片源";
                try { ctx.Stop().Invoke(); } catch { }
                return;
            }
            _loading = false;
        }

        if (Mpv is null || !IsAlive(Mpv))
        {
            return;
        }

        _loadAttempts++;
        _loadStartedAt = DateTime.Now;
        _ = LoadAsync();
    }

    private static bool IsAlive(MpvContext ctx)
    {
        // time-pos 在未加载文件时会报错，用 mute 这种始终可读的选项判断上下文是否还活着
        try { _ = ctx.Mute.Get(); return true; }
        catch { return false; }
    }

    // ---------------- mpv 绑定 ----------------

    /// <summary>由 MpvView 通过 OneWayToSource 绑定注入。</summary>
    [ObservableProperty]
    private MpvContext? _mpv;

    partial void OnMpvChanged(MpvContext? value)
    {
        Attach(value);
    }

    // ---------------- 可观察播放状态 ----------------

    [ObservableProperty] private string _mediaId = string.Empty;
    [ObservableProperty] private string _title = "未命名影片";
    [ObservableProperty] private string _sourceLabel = string.Empty;
    [ObservableProperty] private string _mediaUrl = string.Empty;
    [ObservableProperty] private string _episodeLabel = string.Empty;
    [ObservableProperty] private double _positionSeconds;
    [ObservableProperty] private double _durationSeconds;
    [ObservableProperty] private double _volume = 100;
    [ObservableProperty] private bool _isPaused = true;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isBuffering;
    [ObservableProperty] private double _speed = 1;
    [ObservableProperty] private string _errorMessage = string.Empty;

    partial void OnPositionSecondsChanged(double value) => RaiseProgressDependent();
    partial void OnDurationSecondsChanged(double value) => RaiseProgressDependent();
    partial void OnIsPausedChanged(bool value) => RaiseStateDependent();
    partial void OnSpeedChanged(double value)
    {
        OnPropertyChanged(nameof(SpeedText));
    }
    partial void OnIsBufferingChanged(bool value) => RaiseStateDependent();
    partial void OnErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasError));
    partial void OnEpisodeLabelChanged(string value) => OnPropertyChanged(nameof(HasEpisodeLabel));

    private void RaiseProgressDependent()
    {
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(HasDuration));
        OnPropertyChanged(nameof(StateText));
    }

    private void RaiseStateDependent()
    {
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(ShowBigPlay));
        OnPropertyChanged(nameof(StateText));
    }

    public bool IsPlaying => _loaded && !IsPaused;

    /// <summary>中央大播放键：只有暂停且没在缓冲时才出现，免得和「正在缓冲…」叠在一起。</summary>
    public bool ShowBigPlay => IsPaused && !IsBuffering;

    public bool HasDuration => DurationSeconds > 0;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasEpisodeLabel => !string.IsNullOrWhiteSpace(EpisodeLabel);

    /// <summary>队列里是否还有下一集 / 上一集。</summary>
    public bool HasNext => _queue is { } q && _queueIndex >= 0 && _queueIndex < q.Tracks.Count - 1;

    public bool HasPrevious => _queue is { } q && _queueIndex > 0 && _queueIndex < q.Tracks.Count;

    public bool HasQueue => _queue is { Tracks.Count: > 1 };

    public string QueueText => _queue is { Tracks.Count: > 1 } q
        ? $"{_queueIndex + 1} / {q.Tracks.Count}"
        : string.Empty;

    public double ProgressPercent =>
        DurationSeconds > 0 ? Math.Clamp(PositionSeconds / DurationSeconds, 0, 1) * 100 : 0;

    public string PositionText => FormatTime(PositionSeconds);

    public string DurationText => HasDuration ? FormatTime(DurationSeconds) : "--:--";

    public string SpeedText => $"{Speed:0.##}x";

    public string StateText => IsBuffering
        ? "缓冲中"
        : !_loaded ? (DurationSeconds > 0 ? "已结束" : "准备播放")
        : IsPaused ? "已暂停" : "正在播放";

    private static string FormatTime(double seconds)
    {
        if (seconds < 0) seconds = 0;
        var ts = TimeSpan.FromSeconds(seconds);
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}"
            : $"{ts.Minutes:00}:{ts.Seconds:00}";
    }

    // ---------------- 打开一个片源 ----------------

    /// <summary>
    /// 交给播放器一个片源。Mpv 还没就绪时会先挂起，等上下文到位自动开播。
    /// <paramref name="queue"/> 不为空时，当前集播完会自动切下一集。
    /// </summary>
    public void Play(string url, string title, string sourceLabel, string mediaId,
        double startSeconds, IPlaybackSink? sink,
        PlaybackQueue? queue = null, bool autoNext = true)
    {
        _queue = queue;
        _queueIndex = queue?.Index ?? 0;
        _autoNext = autoNext;

        var track = queue?.Current;
        MediaUrl = (track?.Url ?? url)?.Trim() ?? string.Empty;
        EpisodeLabel = track?.Title ?? string.Empty;
        Title = string.IsNullOrWhiteSpace(title) ? "未命名影片" : title;
        SourceLabel = sourceLabel ?? string.Empty;
        MediaId = mediaId ?? string.Empty;
        _sink = sink;
        _pendingUrl = MediaUrl;
        _pendingStart = Math.Max(0, startSeconds);
        _loaded = false;
        _loading = false;
        _loadingContext = null;
        _loadAttempts = 0;
        ErrorMessage = string.Empty;
        IsBuffering = true;
        IsPaused = true;
        PositionSeconds = _pendingStart;
        _cachedPosition = _pendingStart;
        _cachedDuration = 0;
        DurationSeconds = 0;
        RaiseQueueDependent();

        if (MediaUrl.Length == 0)
        {
            ErrorMessage = "没有片源地址";
            IsBuffering = false;
            return;
        }

        // 换片/换集直接 loadfile 覆盖上一路，不先 Stop：
        // Stop 会触发 EndFile，和新的加载流程抢状态（还可能误触自动连播）。
        ScheduleLoad();
    }

    /// <summary>切到队列里的某一集。</summary>
    private void LoadTrack(int index, double startSeconds)
    {
        if (_queue is null || index < 0 || index >= _queue.Tracks.Count) return;

        _queueIndex = index;
        var track = _queue.Tracks[index];
        MediaUrl = track.Url;
        EpisodeLabel = track.Title;
        _pendingUrl = track.Url;
        _pendingStart = Math.Max(0, startSeconds);
        _loaded = false;
        _loading = false;
        _loadingContext = null;
        _loadAttempts = 0;
        ErrorMessage = string.Empty;
        IsBuffering = true;
        IsPaused = true;
        PositionSeconds = _pendingStart;
        _cachedPosition = _pendingStart;
        _cachedDuration = 0;
        DurationSeconds = 0;
        RaiseQueueDependent();
        ScheduleLoad();
    }

    [RelayCommand]
    private void PlayNext()
    {
        if (HasNext) LoadTrack(_queueIndex + 1, 0);
    }

    [RelayCommand]
    private void PlayPrevious()
    {
        if (HasPrevious) LoadTrack(_queueIndex - 1, 0);
    }

    private void RaiseQueueDependent()
    {
        OnPropertyChanged(nameof(HasNext));
        OnPropertyChanged(nameof(HasPrevious));
        OnPropertyChanged(nameof(HasQueue));
        OnPropertyChanged(nameof(QueueText));
    }

    private async Task LoadAsync()
    {
        if (Mpv is null) return;
        if (_pendingUrl is null) return;
        if (_loaded) return;

        var url = _pendingUrl;
        if (!IsAlive(Mpv)) return;
        _loading = true;
        _loadingContext = Mpv;
        try
        {
            SetPause(true);
            await Mpv.LoadFile(url).InvokeAsync();
        }
        catch (ObjectDisposedException)
        {
            // 上下文在加载途中被 MpvView 重建，等新上下文到了重来
            _loading = false;
        }
        catch (Exception ex)
        {
            _loading = false;
            IsBuffering = false;
            ErrorMessage = $"打开失败：{ex.Message}";
        }
    }

    // ---------------- mpv 事件 ----------------

    private void Attach(MpvContext? ctx)
    {
        if (ReferenceEquals(ctx, _hooked)) return;
        DetachHandlers();

        if (ctx is null) return;
        _hooked = ctx;


        _onFileLoaded = (_, _) => OnLoaded();
        _onEndFile = (_, e) => OnEnded(e);
        _onTimePos = (_, e) => { if (e.NewValue is { } v) _cachedPosition = v; };
        _onDuration = (_, e) => { if (e.NewValue is { } v) _cachedDuration = v; };
        _onVolume = (_, e) => { if (e.NewValue is { } v) _cachedVolume = v; };
        _onSpeed = (_, e) => { if (e.NewValue is { } v) _cachedSpeed = v; };
        _onPause = (_, e) => { if (e.NewValue is { } v) _cachedPaused = v; };
        _onMute = (_, e) => { if (e.NewValue is { } v) _cachedMuted = v; };
        _onPausedForCache = (_, e) => { if (e.NewValue is { } v) _cachedPausedForCache = v; };

        ctx.FileLoaded += _onFileLoaded;
        ctx.EndFile += _onEndFile;

        // MpvView 初始化时会重建渲染器并销毁旧上下文，所有订阅都要能容忍上下文已释放
        TrySubscribe(() => ctx.TimePos.Changed += _onTimePos);
        TrySubscribe(() => ctx.Duration.Changed += _onDuration);
        TrySubscribe(() => ctx.Volume.Changed += _onVolume);
        TrySubscribe(() => ctx.Speed.Changed += _onSpeed);
        TrySubscribe(() => ctx.Pause.Changed += _onPause);
        TrySubscribe(() => ctx.Mute.Changed += _onMute);
        TrySubscribe(() => ctx.PausedForCache.Changed += _onPausedForCache);

        // 网络源（HLS/m3u8）默认会“就近跳到关键帧”，拖到哪里不一定就到哪儿；
        // 打开精确 seek 后绝对定位才会真的落在目标点。
        TrySubscribe(() => ctx.HrSeek.Set(HrSeekOption.Yes));

        _syncTimer.Start();

        // 上下文刚到就补读一次当前值
        try
        {
            if (ctx.Duration.Get() is { } d && d > 0) _cachedDuration = d;
            if (ctx.Volume.Get() is { } vol) _cachedVolume = vol;
        }
        catch { /* 刚初始化的上下文可能取不到，忽略 */ }

        if (_pendingUrl is not null && !_loaded) ScheduleLoad();
    }
    private void DetachHandlers()
    {
        if (_hooked is not null)
        {
            try
            {
                if (_onFileLoaded is not null) _hooked.FileLoaded -= _onFileLoaded;
                if (_onEndFile is not null) _hooked.EndFile -= _onEndFile;
                if (_onTimePos is not null) _hooked.TimePos.Changed -= _onTimePos;
                if (_onDuration is not null) _hooked.Duration.Changed -= _onDuration;
                if (_onVolume is not null) _hooked.Volume.Changed -= _onVolume;
                if (_onSpeed is not null) _hooked.Speed.Changed -= _onSpeed;
                if (_onPause is not null) _hooked.Pause.Changed -= _onPause;
                if (_onMute is not null) _hooked.Mute.Changed -= _onMute;
                if (_onPausedForCache is not null) _hooked.PausedForCache.Changed -= _onPausedForCache;
            }
            catch
            {
                // 上下文可能已被 MpvView 重建并释放，忽略即可
            }
        }
        _hooked = null;
        _syncTimer.Stop();
    }

    private static void TrySubscribe(Action subscribe)
    {
        try { subscribe(); } catch { /* 同上 */ }
    }

    private void OnLoaded()
    {
        Dispatcher.UIThread.Post(() =>
        {
            _loaded = true;
            _loading = false;
            _loadingContext = null;
            _loadAttempts = 0;
            IsBuffering = false;
            ErrorMessage = string.Empty;

            if (_pendingStart > 0)
            {
                try { _hooked?.Seek(_pendingStart, SeekOption.Absolute).Invoke(); } catch { }
                PositionSeconds = _pendingStart;
            }
            else
            {
                _cachedPosition = 0;
                PositionSeconds = 0;
            }

            SetPause(false);
            RaiseStateDependent();
            Emit();
        });
    }

    private void OnEnded(MpvEndFileEventArgs e)
    {
        var endOfFile = e.Reason == MpvEndFileReason.EndOfFile;
        var failed = e.Reason == MpvEndFileReason.Error;

        Dispatcher.UIThread.Post(() =>
        {
            _loaded = false;
            _loading = false;
            _loadingContext = null;
            IsPaused = true;
            IsBuffering = false;
            if (failed)
                ErrorMessage = "播放中断：片源不可用或被拒绝";

            var snapshot = Emit(completed: endOfFile);

            if (endOfFile)
            {
                Completed?.Invoke(this, snapshot);

                // 自动连播：只有正常播完才切，错误结束停在当前集让用户重试。
                if (_autoNext && HasNext)
                {
                    LoadTrack(_queueIndex + 1, 0);
                    return;
                }
            }

            RaiseQueueDependent();
        });
    }

    /// <summary>把 mpv 线程缓存同步到可观察属性。</summary>
    private void SyncFromCache()
    {
        if (!_seeking)
        {
            if (_cachedDuration > 0 && Math.Abs(DurationSeconds - _cachedDuration) > 0.3)
                DurationSeconds = _cachedDuration;

            var pos = _cachedPosition;
            if (_seekPending && !double.IsNaN(_seekPendingTarget))
            {
                // 跳转期间一律以目标位置为准：拖到哪儿，进度条就钉在哪儿，
                // 直到 mpv 真的把播放头挪过去（或超时放弃）。
                pos = _seekPendingTarget;
            }
            if (pos >= 0 && Math.Abs(PositionSeconds - pos) > 0.05)
                PositionSeconds = pos;
        }

        if (Math.Abs(Volume - _cachedVolume) > 0.5) Volume = _cachedVolume;
        if (IsMuted != _cachedMuted) IsMuted = _cachedMuted;
        if (Math.Abs(Speed - _cachedSpeed) > 0.001) Speed = _cachedSpeed;
        // 未加载时保留“已暂停/已结束”状态，别被 mpv 的 pause 值覆盖
        if (_loaded && IsPaused != _cachedPaused) IsPaused = _cachedPaused;

        // 拖动/跳转后的等待缓冲：播放头真正落到目标附近（或超时）才收起，
        // 并且至少亮 0.7s，让“跳转中”这件事看得见，不闪一下就没了。
        if (_seekPending)
        {
            var target = _seekPendingTarget;
            var landed = !double.IsNaN(target) && Math.Abs(_cachedPosition - target) <= 1.5;

            if (!double.IsNaN(target) && !landed && DateTime.UtcNow >= _seekRetryAt && _seekRetryAt > DateTime.MinValue)
            {
                // mpv 没动（HLS 常见：seek 被丢弃后仍上报旧 time-pos），补发一次定位，
                // 最多 4 次，让画面自己走到拖到的地方，而不是把进度条拽回去。
                if (_seekRetries < 4)
                {
                    _seekRetries++;
                    _seekRetryAt = DateTime.UtcNow.AddSeconds(1.1);
                    RequestSeek(target);
                }
            }

            if (DateTime.UtcNow >= _seekPendingUntil
                || (landed && DateTime.UtcNow >= _seekPendingMinUntil))
            {
                _seekPending = false;
                _seekPendingTarget = double.NaN;
                _seekRetryAt = DateTime.MinValue;
            }
        }

        if (_loaded)
        {
            var buffering = _seekPending || _cachedPausedForCache;
            if (IsBuffering != buffering) IsBuffering = buffering;
        }
    }

    // ---------------- 控制 ----------------

    [RelayCommand]
    private void PlayPause()
    {
        if (!_loaded)
        {
            if (MediaUrl.Length > 0)
            {
                // 播完/停止后按播放键：重新加载
                _loading = false;
                _loadAttempts = 0;
                IsBuffering = true;
                ScheduleLoad();
            }
            return;
        }
        SetPause(!IsPaused);
    }

    [RelayCommand]
    private void Backward() => SeekBy(-SeekStep);

    [RelayCommand]
    private void Forward() => SeekBy(SeekStep);

    [RelayCommand]
    private void ToggleMute()
    {
        if (Mpv is null) return;
        try { Mpv.Mute.Set(!IsMuted); } catch { }
        IsMuted = !IsMuted;
        _cachedMuted = IsMuted;
        Emit();
    }

    [RelayCommand]
    private void Stop()
    {
        try
        {
            Mpv?.Stop().Invoke();
            SetPause(true);
        }
        catch { }
        _loaded = false;
        IsBuffering = false;
        RaiseStateDependent();
        Emit();
    }

    public void SetPause(bool paused)
    {
        try { Mpv?.Pause.Set(paused); } catch { }
        IsPaused = paused;
        _cachedPaused = paused;
        RaiseStateDependent();
        Emit();
    }

    /// <summary>设置音量 0~100。</summary>
    public void SetVolume(double volume)
    {
        var v = Math.Clamp(volume, 0, 100);
        try { Mpv?.Volume.Set(v); } catch { }
        Volume = v;
        _cachedVolume = v;

        // 拖出音量时自动解除静音
        if (v > 0 && IsMuted)
        {
            try { Mpv?.Mute.Set(false); } catch { }
            IsMuted = false;
            _cachedMuted = false;
        }

        Emit();
    }

    public void ChangeVolume(double delta) => SetVolume(Volume + delta);

    /// <summary>设置倍速（0.25~4）。</summary>
    public void SetSpeed(double speed)
    {
        var s = Math.Clamp(speed, 0.25, 4);
        try { Mpv?.Speed.Set(s); } catch { }
        Speed = s;
        _cachedSpeed = s;
        Emit();
    }

    [RelayCommand]
    private void CycleSpeed()
    {
        var next = Speed switch
        {
            < 1 => 1,
            < 1.5 => 1.5,
            < 2 => 2,
            _ => 0.75
        };
        SetSpeed(next);
    }

    /// <summary>拖动进度条时用：只更新显示，不发 seek。</summary>
    public void PreviewSeek(double seconds)
    {
        _seeking = true;
        PositionSeconds = Math.Clamp(seconds, 0, Math.Max(DurationSeconds, 0));
    }

    /// <summary>松手时提交 seek。</summary>
    public void CommitSeek()
    {
        _seeking = false;
        SeekToSeconds(PositionSeconds);
    }

    private void SeekBy(double delta) => SeekToSeconds(PositionSeconds + delta);

    public void SeekToSeconds(double seconds)
    {
        if (seconds < 0) seconds = 0;
        if (DurationSeconds > 0) seconds = Math.Min(seconds, DurationSeconds);

        PositionSeconds = seconds;
        _cachedPosition = seconds;

        // 目标位置落地前一直显示“等待缓冲”，避免拖完画面还是旧的却没提示。
        _seekPendingTarget = seconds;
        _seekPending = _loaded;
        _seekPendingUntil = DateTime.UtcNow.AddSeconds(12);
        _seekPendingMinUntil = DateTime.UtcNow.AddMilliseconds(700);
        _seekRetries = 0;
        _seekRetryAt = DateTime.UtcNow.AddSeconds(1.1);
        if (_loaded) IsBuffering = true;

        RequestSeek(seconds);
        Emit();
    }

    /// <summary>
    /// 真正下发定位。优先写 <c>time-pos</c> 属性（对 HLS/网络源更稳，mpv 会从目标点重新拉起缓冲），
    /// 失败再退回 <c>seek</c> 命令；两种都按绝对位置，配合 hr-seek=yes 精确落点。
    /// </summary>
    private void RequestSeek(double seconds)
    {
        if (Mpv is null) return;

        var ok = false;
        try
        {
            Mpv.TimePos.Set(seconds);
            ok = true;
        }
        catch
        {
            // 某些上下文在未加载文件时不接受 time-pos 写入，下面用 seek 命令兜底
        }

        if (!ok)
        {
            try { Mpv.Seek(seconds, SeekOption.Absolute).Invoke(); } catch { }
        }
    }

    public void SeekToFraction(double fraction)
    {
        if (!HasDuration) return;
        SeekToSeconds(Math.Clamp(fraction, 0, 1) * DurationSeconds);
    }

    // ---------------- 快照 ----------------

    /// <summary>立即给出一份当前状态快照。</summary>
    public PlaybackSnapshot Snapshot(bool completed = false) => new()
    {
        MediaId = MediaId,
        Title = Title,
        MediaUrl = MediaUrl,
        PositionSeconds = Math.Max(0, PositionSeconds),
        DurationSeconds = Math.Max(0, DurationSeconds),
        Progress = ProgressPercent / 100,
        Volume = Volume,
        IsMuted = IsMuted,
        IsPaused = IsPaused,
        IsCompleted = completed,
        Speed = Speed,
        UpdatedAt = DateTimeOffset.Now
    };

    private PlaybackSnapshot Emit(bool completed = false)
    {
        var snapshot = Snapshot(completed);
        StateChanged?.Invoke(this, snapshot);

        if (_sink is not null)
        {
            var sink = _sink;
            _ = Task.Run(async () =>
            {
                try { await sink.SaveAsync(snapshot); } catch { /* 落库失败不影响播放 */ }
            });
        }

        return snapshot;
    }

    // ---------------- 清理 ----------------

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _syncTimer.Stop();
        _snapshotTimer.Stop();
        _loadTimer.Stop();
        DetachHandlers();
        _sink = null;
    }
}
