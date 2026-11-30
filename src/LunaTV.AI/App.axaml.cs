using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LunaTV.AI.Services;
using LunaTV.AI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LunaTV.AI;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IStorageService, StorageService>();
        services.AddSingleton<IAIService, AiService>();
        services.AddSingleton<MovieSourceFactory>();
        services.AddSingleton<IPlayerService, ExternalPlayerService>();
        services.AddTransient<MainViewModel>();
        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Views.MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}