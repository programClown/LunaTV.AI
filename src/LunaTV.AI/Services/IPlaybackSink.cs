using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

/// <summary>
/// 播放状态落库的出口。想换成数据库时实现这个接口并在 DI 里替换即可，
/// 播放器本身不需要任何改动。
/// </summary>
public interface IPlaybackSink
{
    /// <summary>保存一次播放快照（可能被高频调用，实现方需自行节流）。</summary>
    Task SaveAsync(PlaybackSnapshot snapshot);
}
