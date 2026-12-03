using Avalonia;
using Avalonia.Media;
using System;
#if DEBUG
using Spyglass.Agent;
#endif
using TKCode.Arc;
using TKCode.Arc.Fonts;

namespace LunaTV.AI;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .UseSpyglass()
#endif
            .WithInterFont()
            .WithArcFonts()
            .WithArcPixelFonts()
            .UseArc(arc =>
                arc.UseArcControls()
                    .UseArcBlocks()
                    // 首帧用 Luna 的强调色起；真正的明暗由 LunaPalette 在窗口创建前接管。
                    .WithTheme(t => t.Appearance(ArcAppearance.Dark).Accent(Color.Parse("#6C5CE7"))))
            .LogToTrace();
}