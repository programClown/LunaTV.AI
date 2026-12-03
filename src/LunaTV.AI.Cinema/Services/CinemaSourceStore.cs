using System.Text.Json;
using LunaTV.AI.Cinema.Models;

namespace LunaTV.AI.Cinema.Services;

/// <summary>源清单的本地文件（sources.json）。放在数据目录里，订阅更新后整体重写。</summary>
public sealed class CinemaSourceStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // AOT 下走源生成的 converter（见 CinemaJsonContext）。
        TypeInfoResolver = CinemaJsonContext.Default
    };

    public sealed record Snapshot(
        DateTime? SubscribedAt,
        string? SubscriptionUrl,
        List<CinemaSource> Sources,
        int SelectionVersion = 0);

    private readonly string _path;

    public CinemaSourceStore(string path) => _path = path;

    public string Path => _path;

    public Snapshot Load()
    {
        if (!File.Exists(_path)) return new Snapshot(null, null, []);

        try
        {
            var json = File.ReadAllText(_path);
            var snapshot = JsonSerializer.Deserialize<Snapshot>(json, Options);
            return snapshot is null
                ? new Snapshot(null, null, [])
                : snapshot with { Sources = snapshot.Sources ?? [] };
        }
        catch (Exception)
        {
            // 配置损坏不该让软件起不来：当成空清单，下次保存会覆盖。
            return new Snapshot(null, null, []);
        }
    }

    public void Save(Snapshot snapshot)
    {
        var directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, Options));
        File.Move(temp, _path, overwrite: true);
    }
}
