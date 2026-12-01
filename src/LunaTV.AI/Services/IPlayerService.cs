using System.Diagnostics;
using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Services;

public interface IPlayerService
{
    /// <summary>把片源交给播放器；startSeconds 用于续播。</summary>
    Task<PlayResult> PlayAsync(Movie movie, AppConfig config, double startSeconds = 0);

    /// <summary>当前播放方式的说明文案。</summary>
    string Describe(AppConfig config);
}

public sealed record PlayResult(bool Ok, string Message);

/// <summary>
/// 外部播放器调度：优先用配置里的播放器路径 + 参数模板启动；
/// 没配置就用系统默认方式打开（浏览器 / 系统播放器）。
/// </summary>
public sealed class ExternalPlayerService : IPlayerService
{
    public string Describe(AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.PlayerPath)) return "系统默认播放器";
        var name = Path.GetFileNameWithoutExtension(config.PlayerPath);
        return File.Exists(config.PlayerPath) ? name : $"{name}（路径不存在）";
    }

    public Task<PlayResult> PlayAsync(Movie movie, AppConfig config, double startSeconds = 0)
    {
        var url = movie.PlayUrl?.Trim() ?? string.Empty;
        if (url.Length == 0)
            return Task.FromResult(new PlayResult(false,
                $"《{movie.Title}》还没有片源地址。到「设置 · 影片源」里接上你的 API，就能直接播放。"));

        try
        {
            if (!string.IsNullOrWhiteSpace(config.PlayerPath))
            {
                if (!File.Exists(config.PlayerPath))
                    return Task.FromResult(new PlayResult(false,
                        $"找不到播放器：{config.PlayerPath}。请到「设置 · 播放器」里检查路径。"));

                var args = string.IsNullOrWhiteSpace(config.PlayerArgs) ? "\"{url}\"" : config.PlayerArgs;
                args = args.Replace("{url}", url, StringComparison.Ordinal)
                           .Replace("{title}", movie.Title, StringComparison.Ordinal);

                Process.Start(new ProcessStartInfo
                {
                    FileName = config.PlayerPath,
                    Arguments = args,
                    UseShellExecute = false
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }

            return Task.FromResult(new PlayResult(true, $"已交给外部播放器：{movie.Title}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new PlayResult(false, $"启动播放器失败：{ex.Message}"));
        }
    }
}
