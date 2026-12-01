using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LunaTV.AI.ViewModels;

namespace LunaTV.AI.Views;

public partial class PlayerView : UserControl
{
    private readonly DispatcherTimer _hideTimer;
    private MpvPlayerWindowModel? _model;
    private bool _draggingSeek;
    private bool _draggingVolume;

    /// <summary>用户要求关闭播放器。</summary>
    public event EventHandler? CloseRequested;

    public PlayerView()
    {
        InitializeComponent();

        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            if (_model?.IsPlaying == true && !_draggingSeek && !_draggingVolume)
                HideControls();
        };

        Root.DoubleTapped += (_, e) =>
        {
            if (IsInteractiveSource(e.Source)) return;
            ToggleFullscreen();
        };

        // 进度条拖动：按下时在 SeekTrack 上捕获指针，拖动/松手统一在 Root 上做隧道处理。
        // 这样即使指针拖出轨道、或事件被其它子元素当成 Source 派发，也一定先经过这里。
        Root.AddHandler(PointerMovedEvent, OnSeekPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        Root.AddHandler(PointerReleasedEvent, OnSeekReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private MpvPlayerWindowModel? Model => DataContext as MpvPlayerWindowModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_model is not null)
            _model.PropertyChanged -= OnModelPropertyChanged;

        _model = Model;

        if (_model is not null)
        {
            _model.PropertyChanged += OnModelPropertyChanged;
            UpdateSeek();
            UpdateVolume();
        }
    }

    private void OnModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MpvPlayerWindowModel.ProgressPercent):
            case nameof(MpvPlayerWindowModel.PositionSeconds):
            case nameof(MpvPlayerWindowModel.DurationSeconds):
                if (!_draggingSeek) UpdateSeek();
                break;

            case nameof(MpvPlayerWindowModel.Volume):
            case nameof(MpvPlayerWindowModel.IsMuted):
                if (!_draggingVolume) UpdateVolume();
                break;

            case nameof(MpvPlayerWindowModel.IsPaused):
            case nameof(MpvPlayerWindowModel.IsPlaying):
            case nameof(MpvPlayerWindowModel.IsBuffering):
                ShowControls();
                if (Model?.IsPlaying == true) _hideTimer.Start();
                else _hideTimer.Stop();
                break;
        }
    }

    // ---------------- 进度 / 音量条 ----------------

    private void UpdateSeek()
    {
        var width = SeekTrack.Bounds.Width;
        if (width <= 0) return;

        var fraction = Model?.ProgressPercent / 100 ?? 0;
        fraction = Math.Clamp(double.IsNaN(fraction) ? 0 : fraction, 0, 1);

        SeekFill.Width = width * fraction;
        SeekThumb.Margin = new Thickness(width * fraction - 6, 0, 0, 0);
        SeekThumb.IsVisible = Model?.HasDuration == true;
    }

    private void UpdateVolume()
    {
        var volume = Model?.IsMuted == true ? 0 : Model?.Volume ?? 0;
        var fraction = Math.Clamp(volume / 100, 0, 1);
        VolumeFill.Width = VolumeTrack.Width * fraction;
    }

    private void OnSeekPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Model?.HasDuration != true) return;
        if (!e.GetCurrentPoint(SeekTrack).Properties.IsLeftButtonPressed) return;

        _draggingSeek = true;
        e.Pointer.Capture(SeekTrack);
        _hideTimer.Stop();
        ShowControls();
        ApplySeekPreview(e.GetPosition(SeekTrack).X);
    }

    private void OnSeekPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_draggingSeek) ApplySeekPreview(e.GetPosition(SeekTrack).X);
        else if (_draggingVolume) ApplyVolume(e.GetPosition(VolumeTrack).X);
    }

    private void OnSeekReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_draggingVolume)
        {
            _draggingVolume = false;
            e.Pointer.Capture(null);
            return;
        }

        if (!_draggingSeek) return;
        // 以松手点为准，避免最后一帧 PointerMoved 丢事件导致落点偏前
        ApplySeekPreview(e.GetPosition(SeekTrack).X);
        _draggingSeek = false;
        e.Pointer.Capture(null);
        Model?.CommitSeek();   // 松手才真正 seek
        _hideTimer.Start();
    }

    private void ApplySeekPreview(double x)
    {
        var width = SeekTrack.Bounds.Width;
        if (width <= 0 || Model is null) return;

        var fraction = Math.Clamp(x / width, 0, 1);
        SeekFill.Width = width * fraction;
        SeekThumb.Margin = new Thickness(width * fraction - 6, 0, 0, 0);
        Model.PreviewSeek(fraction * (Model.DurationSeconds > 0 ? Model.DurationSeconds : 0));
    }

    private void OnVolumePressed(object? sender, PointerPressedEventArgs e)
    {
        _draggingVolume = true;
        e.Pointer.Capture(VolumeTrack);
        ApplyVolume(e.GetPosition(VolumeTrack).X);
    }

    private void ApplyVolume(double x)
    {
        var width = VolumeTrack.Bounds.Width;
        if (width <= 0) return;

        var volume = Math.Clamp(x / width, 0, 1) * 100;
        Model?.SetVolume(volume);
        // 立即回显，不等模型回传
        VolumeFill.Width = VolumeTrack.Width * Math.Clamp(volume / 100, 0, 1);
    }

    // ---------------- 控件按钮 ----------------

    private void OnPlayPauseClick(object? sender, RoutedEventArgs e) => Model?.PlayPauseCommand.Execute(null);

    private void OnBigPlayClick(object? sender, RoutedEventArgs e) => Model?.PlayPauseCommand.Execute(null);

    private void OnBackwardClick(object? sender, RoutedEventArgs e) => Model?.BackwardCommand.Execute(null);

    private void OnForwardClick(object? sender, RoutedEventArgs e) => Model?.ForwardCommand.Execute(null);

    private void OnMuteClick(object? sender, RoutedEventArgs e) => Model?.ToggleMuteCommand.Execute(null);

    private void OnStopClick(object? sender, RoutedEventArgs e) => Model?.StopCommand.Execute(null);

    /// <summary>点击是否落在可交互控件上（按钮/菜单等），这类点击不该被当成“拖窗口”。</summary>
    public static bool IsInteractiveSource(object? source)
    {
        if (source is not Visual v) return false;
        for (var cur = (Visual?)v; cur is not null; cur = cur.GetVisualParent())
        {
            if (cur is Button or MenuItem or RepeatButton or Slider) return true;
        }
        return false;
    }

    private void OnSpeedClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && double.TryParse(tag, out var speed))
            Model?.SetSpeed(speed);
    }

    private void OnFullscreenClick(object? sender, RoutedEventArgs e) => ToggleFullscreen();

    // ---------------- 快捷键提示 ----------------

    /// <summary>快捷键面板是否显示。</summary>
    public bool IsShortcutsVisible => ShortcutPanel.IsVisible;

    public void ToggleShortcuts()
    {
        ShortcutPanel.IsVisible = !ShortcutPanel.IsVisible;
        if (ShortcutPanel.IsVisible)
        {
            _hideTimer.Stop();
            ShowControls();
        }
        else if (Model?.IsPlaying == true)
        {
            _hideTimer.Start();
        }
    }

    public void HideShortcuts()
    {
        if (!ShortcutPanel.IsVisible) return;
        ShortcutPanel.IsVisible = false;
        if (Model?.IsPlaying == true) _hideTimer.Start();
    }

    private void OnShortcutsClick(object? sender, RoutedEventArgs e) => ToggleShortcuts();

    private void OnShortcutPanelPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        HideShortcuts();
    }

    // ---------------- 自动隐藏 ----------------

    private void OnRootPointerMoved(object? sender, PointerEventArgs e)
    {
        ShowControls();
    }

    public void ShowControls()
    {
        Controls.Opacity = 1;
        Controls.IsHitTestVisible = true;
        Cursor = Cursor.Default;

        if (Model?.IsPlaying == true)
            _hideTimer.Start();
    }

    private void HideControls()
    {
        Controls.Opacity = 0;
        // 只藏不卸载命中测试：控件虽然看不见，但第一次点击/拖动仍能落在进度条、按钮上，
        // 不然用户得先晃一下鼠标唤醒控制层，第一下拖动就会被吞掉（表现为“进度条拖不动”）。
        Controls.IsHitTestVisible = true;
        Cursor = new Cursor(StandardCursorType.None);
    }

    public void ToggleFullscreen()
    {
        if (TopLevel.GetTopLevel(this) is not Window w) return;
        w.WindowState = w.WindowState == WindowState.FullScreen
            ? WindowState.Normal
            : WindowState.FullScreen;
        ShowControls();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        UpdateSeek();
        UpdateVolume();
    }

    // ---------------- 键盘 ----------------

    /// <summary>由宿主窗口转发按键。</summary>
    public void HandleKey(KeyEventArgs e)
    {
        var model = Model;
        var isFullscreen = (TopLevel.GetTopLevel(this) as Window)?.WindowState == WindowState.FullScreen;

        switch (e.Key)
        {
            case Key.F1:
            case Key.OemQuestion:
                ToggleShortcuts();
                break;
            case Key.Space:
                model?.PlayPauseCommand.Execute(null);
                break;
            case Key.Left:
                model?.BackwardCommand.Execute(null);
                break;
            case Key.Right:
                model?.ForwardCommand.Execute(null);
                break;
            case Key.Up:
                model?.ChangeVolume(5);
                break;
            case Key.Down:
                model?.ChangeVolume(-5);
                break;
            case Key.M:
                model?.ToggleMuteCommand.Execute(null);
                break;
            case Key.F:
                ToggleFullscreen();
                break;
            case Key.Escape:
                if (ShortcutPanel.IsVisible) HideShortcuts();
                else if (isFullscreen) ToggleFullscreen();
                else CloseRequested?.Invoke(this, EventArgs.Empty);
                break;
            default:
                return;
        }

        ShowControls();
        e.Handled = true;
    }
}
