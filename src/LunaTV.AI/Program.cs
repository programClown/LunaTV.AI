using Avalonia;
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
                    .WithTheme(t => t.Appearance(ArcAppearance.System).Accent(ArcAccentPreset.Neutral)))
            .LogToTrace();
}