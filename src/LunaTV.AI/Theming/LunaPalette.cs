using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;

namespace LunaTV.AI.Theming;

/// <summary>
/// Luna 的配色。整套颜色只通过 ArcDesign 令牌下发，页面里不再有 Luna* 私有资源：
/// 深浅主题各给一套令牌值，Arc 控件与普通 TextBlock 都读同一份资源，切换时一起换。
/// </summary>
public static class LunaPalette
{
    public const string AccentHex = "#6C5CE7";

    /// <summary>当前是否为深色。ThemeSwitcher 初始化时用它对齐外观。</summary>
    public static bool IsDark { get; private set; } = true;

    private static readonly Dictionary<string, string> DarkTokens = new()
    {
        ["Background"] = "#0A0A0E",
        ["Surface"] = "#141420",
        ["SurfaceRaised"] = "#181826",
        ["SurfaceMuted"] = "#101017",
        ["Foreground"] = "#EFEDF7",
        ["TextSecondary"] = "#A9A7BC",
        ["TextMuted"] = "#6E6E80",
        ["Border"] = "#232332",
        ["BorderSubtle"] = "#1A1A24",
        ["BorderStrong"] = "#33334A",
        ["Accent"] = AccentHex,
        ["AccentStrong"] = "#7C6DF0",
        ["AccentSubtle"] = "#1B1630",
        ["AccentForeground"] = "#FFFFFF",
        ["ControlOn"] = AccentHex,
        ["ControlOnSubtle"] = "#1B1630",
        ["ControlGlyph"] = "#0A0A0E",
        ["ControlTrack"] = "#2A2A3C",
        ["ControlTrackHover"] = "#34344A",
        ["ControlThumb"] = "#EFEDF7",
        ["ControlThumbOn"] = "#FFFFFF",
        ["ControlFill"] = "#1B1B29",
        ["FocusRing"] = "#766C5CE7",
    };

    private static readonly Dictionary<string, string> LightTokens = new()
    {
        ["Background"] = "#F5F5FA",
        ["Surface"] = "#FFFFFF",
        ["SurfaceRaised"] = "#FFFFFF",
        ["SurfaceMuted"] = "#FAFAFE",
        ["Foreground"] = "#1B1A26",
        ["TextSecondary"] = "#55536A",
        ["TextMuted"] = "#8A88A0",
        ["Border"] = "#E2E1EF",
        ["BorderSubtle"] = "#EEEDF6",
        ["BorderStrong"] = "#D6D5E4",
        ["Accent"] = AccentHex,
        ["AccentStrong"] = "#5B4BD6",
        ["AccentSubtle"] = "#EFEDFF",
        ["AccentForeground"] = "#FFFFFF",
        ["ControlOn"] = AccentHex,
        ["ControlOnSubtle"] = "#EFEDFF",
        ["ControlGlyph"] = "#1B1A26",
        ["ControlTrack"] = "#E4E3F0",
        ["ControlTrackHover"] = "#DBDAE9",
        ["ControlThumb"] = "#FFFFFF",
        ["ControlThumbOn"] = "#FFFFFF",
        ["ControlFill"] = "#F1F0FA",
        ["FocusRing"] = "#766C5CE7",
    };

    /// <summary>
    /// 把 Luna 色板写进 Arc 主题。Appearance 决定 Arc 自己算出来的那部分（阴影、状态色等），
    /// Token 覆盖只点名品牌色与三档中性色，其余仍交给 Arc 维护。
    /// </summary>
    public static void Apply(bool dark)
    {
        IsDark = dark;

        if (Application.Current is { } app)
            app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;

        var tokens = dark ? DarkTokens : LightTokens;

        ArcTheme.Apply(theme =>
        {
            theme.Appearance(dark ? ArcAppearance.Dark : ArcAppearance.Light)
                 .Accent(Color.Parse(AccentHex))
                 // 桌面信息密度：控件 28/34/40 高、圆角收一档，默认尺寸偏大。
                 .Compact();

            foreach (var pair in tokens)
                theme.Token(pair.Key, pair.Value);
        });
    }

    /// <summary>供设计器/测试读取当前色板，界面本身只认 Arc 令牌。</summary>
    public static IReadOnlyDictionary<string, string> Tokens(bool dark) => dark ? DarkTokens : LightTokens;

    /// <summary>
    /// 播放器固定深色：把深色令牌写进播放器窗口自己的 ResourceDictionary。
    /// 键是 <see cref="ArcDesignTokenKind"/>，Arc 控件模板里的 DynamicResource 会先命中这一层，
    /// 所以主界面切到浅色时播放器不跟着变。
    /// </summary>
    public static void ApplyPlayerDark(IResourceDictionary resources)
    {
        foreach (var pair in DarkTokens)
        {
            if (Enum.TryParse<ArcDesignTokenKind>(pair.Key, out var kind))
                resources[kind] = new SolidColorBrush(Color.Parse(pair.Value));
        }

        // 状态色不在 Luna 的 22 个品牌/中性令牌里，这里补一套深色值。
        foreach (var pair in PlayerStateTokens)
        {
            if (Enum.TryParse<ArcDesignTokenKind>(pair.Key, out var kind))
                resources[kind] = new SolidColorBrush(Color.Parse(pair.Value));
        }
    }

    private static readonly Dictionary<string, string> PlayerStateTokens = new()
    {
        ["Success"] = "#4CD676",
        ["SuccessSubtle"] = "#294CD676",
        ["Warning"] = "#FFB90F",
        ["WarningSubtle"] = "#29FFB90F",
        ["Danger"] = "#FF817A",
        ["DangerSubtle"] = "#29FF817A",
        ["Scrim"] = "#8C000000",
    };
}
