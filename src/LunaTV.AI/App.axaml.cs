using System;
using System.IO;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using LunaTV.AI.Cinema;
using LunaTV.AI.Services;
using LunaTV.AI.Storage;
using LunaTV.AI.Theming;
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

        // 两个库都以服务形式接入：片源/搜索走 Cinema，历史/配置走 Storage。
        services.AddStorage();
        services.AddCinema(StoragePaths.Sources);

        services.AddSingleton<IAIService, AiService>();
        services.AddSingleton<IPlaybackSink, HistoryPlaybackSink>();
        services.AddSingleton<ExternalPlayerService>();
        services.AddSingleton<EmbeddedPlayerService>();
        services.AddSingleton<IPlayerService, PlayerRouter>();
        services.AddSingleton<DownloadService>();
        services.AddSingleton<SpeechInputService>();
        services.AddTransient<MainViewModel>();
        services.AddSingleton<DownloadsViewModel>();

        Services = services.BuildServiceProvider();

        LunaPalette.Apply(ReadTheme() != "Light");

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Views.MainWindow();

            // 命令行直接起播：LunaTV.AI.exe --play "<地址或本地文件>"
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "--play");
            if (index >= 0 && index + 1 < args.Length)
            {
                var url = args[index + 1];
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

    /// <summary>启动时先按 config.json 决定配色，避免首帧闪一下另一种主题。</summary>
    private static string ReadTheme()
    {
        try
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LunaTV.AI", "config.json");
            if (!File.Exists(path))
                return "Dark";

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("Theme", out var theme) ? theme.GetString() ?? "Dark" : "Dark";
        }
        catch (Exception)
        {
            return "Dark";
        }
    }
}
