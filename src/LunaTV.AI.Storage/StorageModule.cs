using LunaTV.AI.Storage.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace LunaTV.AI.Storage;

/// <summary>存储服务的注册入口：<c>services.AddStorage()</c>。</summary>
public static class StorageModule
{
    /// <param name="rootDirectory">数据目录，默认 <see cref="StoragePaths.Root"/>。</param>
    public static IServiceCollection AddStorage(this IServiceCollection services, string? rootDirectory = null)
    {
        var root = string.IsNullOrWhiteSpace(rootDirectory) ? StoragePaths.Root : rootDirectory;
        Directory.CreateDirectory(root);

        services.AddSingleton(new HistoryDatabase(Path.Combine(root, "luna.db")));
        services.AddSingleton<IHistoryStore, SqliteHistoryStore>();
        services.AddSingleton<IDownloadStore, SqliteDownloadStore>();
        services.AddSingleton<IConfigStore>(_ => new JsonConfigStore(Path.Combine(root, "config.json")));

        return services;
    }
}
