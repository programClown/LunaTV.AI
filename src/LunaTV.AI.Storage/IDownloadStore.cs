using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Storage;

/// <summary>下载记录的持久化。</summary>
public interface IDownloadStore
{
    Task<IReadOnlyList<DownloadRecord>> LoadAsync(int limit = 200, CancellationToken ct = default);

    Task SaveAsync(DownloadRecord record, CancellationToken ct = default);

    Task RemoveAsync(string id, CancellationToken ct = default);

    /// <summary>清掉所有已结束的记录。</summary>
    Task ClearFinishedAsync(CancellationToken ct = default);
}
