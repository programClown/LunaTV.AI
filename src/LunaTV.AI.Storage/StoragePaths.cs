namespace LunaTV.AI.Storage;

/// <summary>
/// 数据目录约定。默认落在 <c>%AppData%\LunaTV.AI</c>；
/// 便携版在 exe 旁边放一个 <c>portable.txt</c> 标记，全部数据改落到 <c>exe\data</c>，
/// 整个目录拷走即可迁移。
/// </summary>
public static class StoragePaths
{
    /// <summary>便携标记文件名，与 exe 同目录。</summary>
    public const string PortableMarker = "portable.txt";

    public static string Root { get; } = ResolveRoot();

    /// <summary>SQLite 数据库（播放记录、下载记录）。</summary>
    public static string Database { get; } = Path.Combine(Root, "luna.db");

    /// <summary>应用配置。</summary>
    public static string Config { get; } = Path.Combine(Root, "config.json");

    /// <summary>片源清单。</summary>
    public static string Sources { get; } = Path.Combine(Root, "sources.json");

    /// <summary>旧版 JSON 播放记录，仅用于一次性导入。</summary>
    public static string LegacyHistory { get; } = Path.Combine(Root, "history.json");

    public static bool IsPortable { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, PortableMarker));

    public static void Ensure()
    {
        Directory.CreateDirectory(Root);
    }

    private static string ResolveRoot()
    {
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LunaTV.AI");
        try
        {
            var exeDirectory = AppContext.BaseDirectory;
            if (!string.IsNullOrEmpty(exeDirectory) && File.Exists(Path.Combine(exeDirectory, PortableMarker)))
                return Path.Combine(exeDirectory, "data");
        }
        catch (Exception)
        {
            // 取不到 exe 目录（极少见）就走 AppData，不影响启动。
        }

        return appData;
    }
}
