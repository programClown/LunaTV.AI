using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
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
        services.AddSingleton<IPlaybackSink, HistoryPlaybackSink>();
        services.AddSingleton<ExternalPlayerService>();
        services.AddSingleton<EmbeddedPlayerService>();
        services.AddSingleton<IPlayerService, PlayerRouter>();
        services.AddTransient<MainViewModel>();
        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Views.MainWindow();

            // 命令行直接起播：LunaTV.AI.exe --play "<地址或本地文件>"
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "--play");
            if (i >= 0 && i + 1 < args.Length)
            {
                var url = args[i + 1];
                Dispatcher.UIThread.Post(() =>
                {
                    var sink = Services.GetRequiredService<IPlaybackSink>();
                    var player = new Views.MpvPlayerWindow();
                    player.Play(new Models.Movie
                    {
                        PlayUrl = url,
                        Title = Path.GetFileName(url) is { Length: > 0 } name ? name : url,
                        Source = "命令行"
                    }, 0, sink);
                    player.Show();
                }, DispatcherPriority.Background);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}