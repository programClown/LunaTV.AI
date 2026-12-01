using LunaTV.AI.Models;
using LunaTV.AI.Storage;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Services;

/// <summary>
/// 播放状态落库：把播放器广播的快照写进 SQLite 的 history 表。
/// 节流 3 秒，并且上一次没写完就丢弃本次，避免拖慢播放。
/// </summary>
public sealed class HistoryPlaybackSink : IPlaybackSink
{
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(3);

    private readonly IHistoryStore _history;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _lastWriteAt = DateTime.MinValue;

    public HistoryPlaybackSink(IHistoryStore history) => _history = history;

    public async Task SaveAsync(PlaybackSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.MediaUrl)) return;

        var now = DateTime.Now;
        var completed = snapshot.IsCompleted;
        if (!completed && now - _lastWriteAt < MinInterval) return;
        if (!await _gate.WaitAsync(0).ConfigureAwait(false)) return;

        try
        {
            var id = ResolveId(snapshot);
            var item = await _history.GetAsync(id).ConfigureAwait(false);

            if (item is null)
            {
                item = new HistoryItem
                {
                    Id = id,
                    Title = string.IsNullOrWhiteSpace(snapshot.Title) ? snapshot.MediaUrl : snapshot.Title,
                    PlayUrl = snapshot.MediaUrl,
                    WatchedAt = snapshot.UpdatedAt.LocalDateTime
                };
            }

            item.WatchedAt = DateTime.Now;
            item.PlayUrl = snapshot.MediaUrl;
            item.DurationSeconds = Math.Max(item.DurationSeconds, snapshot.DurationSeconds);
            item.PositionSeconds = completed ? 0 : Math.Max(0, snapshot.PositionSeconds);
            item.Progress = completed
                ? 1
                : snapshot.DurationSeconds > 0
                    ? Math.Clamp(snapshot.PositionSeconds / snapshot.DurationSeconds, 0, 1)
                    : item.Progress;
            item.Volume = Math.Clamp(snapshot.Volume, 0, 100);
            item.IsMuted = snapshot.IsMuted;

            await _history.SaveAsync(item).ConfigureAwait(false);
            _lastWriteAt = now;
        }
        catch (Exception)
        {
            // 落库失败不能影响播放。
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string ResolveId(PlaybackSnapshot snapshot) =>
        string.IsNullOrWhiteSpace(snapshot.MediaId) ? snapshot.MediaUrl : snapshot.MediaId;
}
