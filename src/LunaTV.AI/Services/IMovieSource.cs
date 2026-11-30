using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

/// <summary>影片源：把一条关键词变成影片列表。</summary>
public interface IMovieSource
{
    /// <summary>当前源的展示名，用于界面提示。</summary>
    string DisplayName { get; }

    Task<IReadOnlyList<Movie>> SearchAsync(string keyword, CancellationToken ct = default);
}

/// <summary>按配置决定用哪个源：填了 API 地址就走远端，否则用内置示例库。</summary>
public sealed class MovieSourceFactory
{
    public IMovieSource Create(AppConfig config) =>
        config.MovieSourceConfigured
            ? new HttpMovieSource(config)
            : new DemoMovieSource();
}
