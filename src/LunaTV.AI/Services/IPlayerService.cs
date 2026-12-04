using System.Diagnostics;
using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Services;

public interface IPlayerService
{
    /// <summary>把片源交给播放器；startSeconds 用于续播，queue 用于自动连播。</summary>
    Task<PlayResult> PlayAsync(
        Movie movie, AppConfig config, double startSeconds = 0, PlaybackQueue? queue = null);

    /// <summary>当前播放方式的说明文案。</summary>
    string Describe(AppConfig config);
}

public sealed record PlayResult(bool Ok, string Message);

/// <summary>
/// 用系统默认浏览器打开片源地址。详情页打开「用默认浏览器播放」时走这条路，
/// 适合浏览器里装着播放插件、或者只想把链接留在浏览器里的场景。
/// </summary>
public sealed class BrowserPlayerService : IPlayerService
{
    public string Describe(AppConfig config) => "默认浏览器";

    public Task<PlayResult> PlayAsync(
        Movie movie, AppConfig config, double startSeconds = 0, PlaybackQueue? queue = null)
    {
        var url = movie.PlayUrl?.Trim() ?? string.Empty;
        if (url.Length == 0)
            return Task.FromResult(new PlayResult(false,
                $"《{movie.Title}》还没有片源地址，先在详情页解析一次。"));

        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            return Task.FromResult(new PlayResult(true, $"已用浏览器打开：{movie.Title}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new PlayResult(false, $"打开浏览器失败：{ex.Message}"));
        }
    }
}

/// <summary>按详情页开关在「应用内 Luna 播放器 / 默认浏览器」之间切换。</summary>
public sealed class PlayerRouter : IPlayerService
{
    private readonly EmbeddedPlayerService _embedded;
    private readonly BrowserPlayerService _browser;

    public PlayerRouter(EmbeddedPlayerService embedded, BrowserPlayerService browser)
    {
        _embedded = embedded;
        _browser = browser;
    }

    public string Describe(AppConfig config) =>
        config.OpenInBrowser ? _browser.Describe(config) : _embedded.Describe(config);

    public Task<PlayResult> PlayAsync(
        Movie movie, AppConfig config, double startSeconds = 0, PlaybackQueue? queue = null) =>
        config.OpenInBrowser
            ? _browser.PlayAsync(movie, config, startSeconds, queue)
            : _embedded.PlayAsync(movie, config, startSeconds, queue);
}
