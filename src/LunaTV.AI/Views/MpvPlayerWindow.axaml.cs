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
/// 播放器窗口：一层无边框外壳，真正的播放界面在 <see cref="PlayerView"/> 里，
/// 这个外壳也可以被任意宿主复用（PlayerView 自身不依赖窗口）。
/// </summary>
public partial class MpvPlayerWindow : TKCode.Arc.ArcWindow
{
    private readonly MpvPlayerWindowModel _model;

    public MpvPlayerWindow()
    {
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

    /// <summary>四边/四角的缩放热区，Tag 指明方向。</summary>
    private void OnResizeGrip(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (sender is not Control { Tag: string direction }) return;

        var edge = direction switch
        {
            "North" => WindowEdge.North,
            "South" => WindowEdge.South,
            "West" => WindowEdge.West,
            "East" => WindowEdge.East,
            "NorthWest" => WindowEdge.NorthWest,
            "NorthEast" => WindowEdge.NorthEast,
            "SouthWest" => WindowEdge.SouthWest,
            "SouthEast" => WindowEdge.SouthEast,
            _ => WindowEdge.SouthEast,
        };

        e.Handled = true;
        BeginResizeDrag(edge, e);
    }

    /// <summary>对外入口：打开一个片源。</summary>
    public void Play(Movie movie, double startSeconds, IPlaybackSink? sink)
    {
        var original = movie.PlayUrl?.Trim() ?? string.Empty;

        _model.Play(
            original,
            movie.Title,
            string.IsNullOrWhiteSpace(movie.Source) ? "Luna 播放器" : movie.Source,
            movie.Id,
            startSeconds,
            sink);
    }

    public MpvPlayerWindowModel Model => _model;

    protected override void OnClosed(EventArgs e)
    {
        try { _model.Dispose(); }
        catch (ObjectDisposedException) { /* mpv 上下文已先一步释放 */ }
        base.OnClosed(e);
    }
}
