using LunaTV.AI.Cinema.Cms;
using LunaTV.AI.Cinema.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LunaTV.AI.Cinema;

/// <summary>把片源 / 搜索 / 详情能力注册成服务。主程序只需要 <c>services.AddCinema(path)</c>。</summary>
public static class CinemaModule
{
    /// <param name="sourcesFilePath">sources.json 的落盘位置。</param>
    public static IServiceCollection AddCinema(this IServiceCollection services, string sourcesFilePath)
    {
        services.AddSingleton<CinemaSourceStore>(_ => new CinemaSourceStore(sourcesFilePath));
        services.AddSingleton<CmsClient>();
        services.AddSingleton<CinemaCatalog>();
        services.AddSingleton<CinemaSearchService>();
        services.AddSingleton<CinemaDetailService>();
        services.AddSingleton<ICinemaLibrary>(provider => new CinemaLibrary(
            provider.GetRequiredService<CinemaSearchService>(),
            provider.GetRequiredService<CinemaDetailService>(),
            provider.GetRequiredService<CinemaCatalog>(),
            provider.GetRequiredService<CinemaSourceStore>(),
            provider.GetRequiredService<CmsClient>()));

        return services;
    }
}
