using System.Text.Json;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Storage;

/// <summary>
/// 旧版 <c>history.json</c> 的一次性搬迁：导入成功后把源文件改名为
/// <c>history.imported.json</c>，避免每次启动重复导入。
/// </summary>
public static class LegacyHistoryImporter
{
    public static async Task<int> RunAsync(IHistoryStore store, string legacyFile, CancellationToken ct = default)
    {
        if (!File.Exists(legacyFile)) return 0;

        List<HistoryItem>? items;
        try
        {
            items = JsonSerializer.Deserialize(File.ReadAllText(legacyFile), StorageJsonContext.Default.ListHistoryItem);
        }
        catch (Exception)
        {
            items = null;
        }

        var count = 0;
        if (items is not null)
        {
            foreach (var item in items.Where(i => !string.IsNullOrWhiteSpace(i.Id)))
            {
                item.WatchedAt = DateTime.Now.AddMinutes(-count);
                await store.SaveAsync(item, ct).ConfigureAwait(false);
                count++;
            }
        }

        try
        {
            File.Move(legacyFile, legacyFile.Replace(".json", ".imported.json", StringComparison.Ordinal), true);
        }
        catch (Exception)
        {
            // 迁移失败不影响主流程。
        }

        return count;
    }
}
