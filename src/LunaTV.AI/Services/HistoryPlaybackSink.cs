using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

/// <summary>
/// 默认的落库实现：把播放进度写回 history.json（与历史记录共用一个文件）。
/// 换成 SQLite / 服务端时，只要实现 IPlaybackSink 并替换 DI 注册即可。
/// </summary>
public sealed class HistoryPlaybackSink : IPlaybackSink
{
    private readonly IStorageService _storage;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _lastWriteAt = DateTime.MinValue;

    /// <summary>两次落盘的最小间隔，避免每帧写文件。</summary>
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(3);

    public HistoryPlaybackSink(IStorageService storage) => _storage = storage;

    public async Task SaveAsync(PlaybackSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.MediaUrl)) return;

        var now = DateTime.Now;
        var completed = snapshot.IsCompleted;
        if (!completed && now - _lastWriteAt < MinInterval) return;

        if (!await _gate.WaitAsync(0)) return; // 上一次还没写完，直接丢掉这次
        try
        {
            var items = await _storage.LoadHistoryAsync();
            var target = Find(items, snapshot);
            if (target is null)
            {
                // 历史里还没有这条，补一条，保证进度一样能落库
                target = new HistoryItem
                {
                    Id = string.IsNullOrEmpty(snapshot.MediaId) ? snapshot.MediaUrl : snapshot.MediaId,
                    Title = string.IsNullOrWhiteSpace(snapshot.Title) ? snapshot.MediaUrl : snapshot.Title,
                    PlayUrl = snapshot.MediaUrl,
                };
                items.Insert(0, target);
            }

            target.Progress = completed
                ? 1
                : snapshot.Progress > 0 ? snapshot.Progress : target.Progress;
            target.PositionSeconds = completed ? 0 : Math.Max(0, snapshot.PositionSeconds);
            target.DurationSeconds = Math.Max(0, snapshot.DurationSeconds);
            target.Volume = Math.Clamp(snapshot.Volume, 0, 100);
            target.IsMuted = snapshot.IsMuted;
            target.WatchedAt = snapshot.UpdatedAt.LocalDateTime;

            await _storage.SaveHistoryAsync(items);
            _lastWriteAt = now;
        }
        catch
        {
            // 落库失败不能影响播放
        }
        finally
        {
            _gate.Release();
        }
    }

    private static HistoryItem? Find(List<HistoryItem> items, PlaybackSnapshot snapshot)
    {
        if (!string.IsNullOrEmpty(snapshot.MediaId))
        {
            var byId = items.FirstOrDefault(h => h.Id == snapshot.MediaId);
            if (byId is not null) return byId;
        }

        return items.FirstOrDefault(h => h.PlayUrl == snapshot.MediaUrl);
    }
}
