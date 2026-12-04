using Avalonia.Threading;
using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;
using LunaTV.AI.Views;

namespace LunaTV.AI.Services;

/// <summary>
/// 应用内播放：复用同一个 Luna 播放器窗口（内置 mpv），
/// 换片 / 换集只替换队列，不再每点一次就弹一个新窗口。
/// </summary>
public sealed class EmbeddedPlayerService : IPlayerService
{
    private readonly IPlaybackSink _sink;
    private MpvPlayerWindow? _window;

    public EmbeddedPlayerService(IPlaybackSink sink) => _sink = sink;

    public string Describe(AppConfig config) => "应用内 Luna 播放器";

    public Task<PlayResult> PlayAsync(
        Movie movie, AppConfig config, double startSeconds = 0, PlaybackQueue? queue = null)
    {
        var url = movie.PlayUrl?.Trim() ?? string.Empty;
        if (url.Length == 0)
            return Task.FromResult(new PlayResult(false,
                $"《{movie.Title}》还没有片源地址。到「设置 · 影片源」里接上你的 API，就能直接播放。"));

        Dispatcher.UIThread.Post(() =>
        {
            if (_window is null)
            {
                _window = new MpvPlayerWindow();
                _window.Closed += (_, _) => _window = null;
                _window.Show();
            }
            else if (!_window.IsVisible)
            {
                _window.Show();
            }

            _window.Play(movie, startSeconds, _sink, queue, config.AutoPlayNext);
            _window.Activate();
        });

        return Task.FromResult(new PlayResult(true, $"正在应用内播放：{movie.Title}"));
    }
}
