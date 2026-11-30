namespace LunaTV.AI.Services;

public interface IStorageService
{
    Task<List<Models.HistoryItem>> LoadHistoryAsync();
    Task SaveHistoryAsync(List<Models.HistoryItem> items);
    Task<Models.AppConfig> LoadConfigAsync();
    Task SaveConfigAsync(Models.AppConfig config);
}