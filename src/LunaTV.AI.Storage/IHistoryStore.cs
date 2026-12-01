using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Storage;

/// <summary>播放记录读写。界面只依赖这个接口。</summary>
public interface IHistoryStore
{
    /// <summary>按最近观看时间倒序取记录。</summary>
    Task<IReadOnlyList<HistoryItem>> LoadAsync(int limit = 300, CancellationToken ct = default);

    /// <summary>按 Id 精确取一条，用于播放进度回写时复用已有元数据。</summary>
    Task<HistoryItem?> GetAsync(string id, CancellationToken ct = default);

    /// <summary>插入或更新一条记录（以 <see cref="HistoryItem.Id"/> 为准）。</summary>
    Task SaveAsync(HistoryItem item, CancellationToken ct = default);

    Task RemoveAsync(string id, CancellationToken ct = default);

    Task ClearAsync(CancellationToken ct = default);
}
