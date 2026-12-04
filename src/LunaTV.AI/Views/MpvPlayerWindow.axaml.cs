using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LunaTV.AI.Models;
using LunaTV.AI.Services;
using LunaTV.AI.ViewModels;

namespace LunaTV.AI.Views;

/// <summary>
/// 播放器窗口：原生标题栏 + 一块纯播放画面，真正的播放界面在 <see cref="PlayerView"/> 里，
/// 这个外壳也可以被任意宿主复用（PlayerView 自身不依赖窗口）。
/// </summary>
public partial class MpvPlayerWindow : TKCode.Arc.ArcWindow
{
    private readonly MpvPlayerWindowModel _model;

    public MpvPlayerWindow()
    {
        // 播放器固定深色：在窗口自己的资源里覆盖 Arc 令牌，主界面切浅色时这里不受影响。
        Theming.LunaPalette.ApplyPlayerDark(Resources);

        InitializeComponent();

        _model = new MpvPlayerWindowModel();
        DataContext = _model;

        // MpvView 的上下文可能在窗口初始化时就已创建（Direct 属性只抬升一次），
        // DataContext 赋值后再补一次，保证模型拿到 mpv 句柄。
        if (Player.Video.MpvContext is { } ctx && _model.Mpv is null)
            _model.Mpv = ctx;

        Player.CloseRequested += (_, _) => Close();

        AddHandler(KeyDownEvent, (_, e) => Player.HandleKey(e), RoutingStrategies.Tunnel);
    }

    /// <summary>标题栏上的快捷键提示按钮。</summary>
    private void OnShortcutsClick(object? sender, RoutedEventArgs e) => Player.ToggleShortcuts();

    /// <summary>全屏时收起标题栏，退出全屏自动恢复。</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
            IsTitleBarVisible = WindowState != WindowState.FullScreen;
    }

    /// <summary>对外入口：打开一个片源，可带剧集队列。</summary>
    public void Play(
        Movie movie, double startSeconds, IPlaybackSink? sink,
        PlaybackQueue? queue = null, bool autoNext = true)
    {
        var original = movie.PlayUrl?.Trim() ?? string.Empty;

        _model.Play(
            original,
            movie.Title,
            string.IsNullOrWhiteSpace(movie.Source) ? "Luna 播放器" : movie.Source,
            movie.Id,
            startSeconds,
            sink,
            queue,
            autoNext);
    }

    public MpvPlayerWindowModel Model => _model;

    protected override void OnClosed(EventArgs e)
    {
        try { _model.Dispose(); }
        catch (ObjectDisposedException) { /* mpv 上下文已先一步释放 */ }
        base.OnClosed(e);
    }
}
