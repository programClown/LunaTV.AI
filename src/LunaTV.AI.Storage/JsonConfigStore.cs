using System.Text.Json;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Storage;

/// <summary>应用配置读写。</summary>
public interface IConfigStore
{
    Task<AppConfig> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(AppConfig config, CancellationToken ct = default);
}

/// <summary>config.json 版实现：读失败退回默认值，写用临时文件替换避免半截文件。</summary>
public sealed class JsonConfigStore : IConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // AOT 下没有反射元数据可用，全部走源生成的 converter。
        TypeInfoResolver = StorageJsonContext.Default
    };

    private readonly string _path;

    public JsonConfigStore(string path) => _path = path;

    public Task<AppConfig> LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_path)) return Task.FromResult(new AppConfig());

        try
        {
            var json = File.ReadAllText(_path);
            var config = JsonSerializer.Deserialize<AppConfig>(json, Options);
            return Task.FromResult(config ?? new AppConfig());
        }
        catch (Exception)
        {
            // 配置损坏不应该阻止启动：先给默认值，用户保存时自然修复。
            return Task.FromResult(new AppConfig());
        }
    }

    public Task SaveAsync(AppConfig config, CancellationToken ct = default)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(config, Options));
        File.Move(temp, _path, overwrite: true);
        return Task.CompletedTask;
    }
}
