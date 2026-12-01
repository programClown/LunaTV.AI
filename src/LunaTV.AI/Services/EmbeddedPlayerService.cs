using Avalonia.Threading;
using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;
using LunaTV.AI.Views;

namespace LunaTV.AI.Services;

/// <summary>
/// 应用内播放：打开 Luna 播放器窗口（内置 mpv），并把播放状态接给 <see cref="IPlaybackSink"/>。
/// </summary>
public sealed class EmbeddedPlayerService : IPlayerService
{
    private readonly IPlaybackSink _sink;

    public EmbeddedPlayerService(IPlaybackSink sink) => _sink = sink;

    public string Describe(AppConfig config) => "应用内 Luna 播放器";

    public Task<PlayResult> PlayAsync(Movie movie, AppConfig config, double startSeconds = 0)
    {
        var url = movie.PlayUrl?.Trim() ?? string.Empty;
        if (url.Length == 0)
            return Task.FromResult(new PlayResult(false,
                $"《{movie.Title}》还没有片源地址。到「设置 · 影片源」里接上你的 API，就能直接播放。"));

        Dispatcher.UIThread.Post(() =>
        {
            var window = new MpvPlayerWindow();
            window.Play(movie, startSeconds, _sink);
            window.Show();
        });

        return Task.FromResult(new PlayResult(true, $"正在应用内播放：{movie.Title}"));
    }
}

/// <summary>按配置在「应用内播放器 / 外部播放器」之间切换。</summary>
public sealed class PlayerRouter : IPlayerService
{
    private readonly EmbeddedPlayerService _embedded;
    private readonly ExternalPlayerService _external;

    public PlayerRouter(EmbeddedPlayerService embedded, ExternalPlayerService external)
    {
        _embedded = embedded;
        _external = external;
    }

    public string Describe(AppConfig config) =>
        config.UseEmbeddedPlayer ? _embedded.Describe(config) : _external.Describe(config);

    public Task<PlayResult> PlayAsync(Movie movie, AppConfig config, double startSeconds = 0) =>
        config.UseEmbeddedPlayer
            ? _embedded.PlayAsync(movie, config, startSeconds)
            : _external.PlayAsync(movie, config, startSeconds);
}
