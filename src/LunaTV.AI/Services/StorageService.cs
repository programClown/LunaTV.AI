using System.Text.Json;
using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

public class StorageService : IStorageService
{
    private static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LunaTV.AI");
    private static readonly string HistoryFile = Path.Combine(DataDir, "history.json");
    private static readonly string ConfigFile = Path.Combine(DataDir, "config.json");

    public StorageService()
    {
        if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir);
    }

    public async Task<List<HistoryItem>> LoadHistoryAsync()
    {
        if (!File.Exists(HistoryFile)) return new List<HistoryItem>();
        var json = await File.ReadAllTextAsync(HistoryFile);
        return JsonSerializer.Deserialize<List<HistoryItem>>(json) ?? new List<HistoryItem>();
    }

    public async Task SaveHistoryAsync(List<HistoryItem> items)
    {
        var json = JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(HistoryFile, json);
    }

    public async Task<AppConfig> LoadConfigAsync()
    {
        if (!File.Exists(ConfigFile)) return new AppConfig();
        try
        {
            var json = await File.ReadAllTextAsync(ConfigFile);
            return JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
        }
        catch { return new AppConfig(); }
    }

    public async Task SaveConfigAsync(AppConfig config)
    {
        var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(ConfigFile, json);
    }
}