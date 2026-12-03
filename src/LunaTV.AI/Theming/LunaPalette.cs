using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TKCode.Arc;

namespace LunaTV.AI.Theming;

/// <summary>
/// Luna 的配色。切换主题时把令牌写进 Application.Resources：
/// Luna* 是本项目自己的语义色，Arc* 是 Arc 控件库那套 Surface / Foreground / Accent 资源键，
/// 一起覆盖才能让标题栏、输入框、开关、按钮全部跟着换皮。
/// </summary>
public static class LunaPalette
{
    private static readonly Dictionary<string, string> DarkLuna = new()
    {
        ["LunaBg"] = "#0A0A0E",
        ["LunaSide"] = "#0D0D13",
        ["LunaCard"] = "#141420",
        ["LunaCardHover"] = "#1B1B29",
        ["LunaTint"] = "#101017",
        ["LunaBorder"] = "#232332",
        ["LunaBorderSoft"] = "#1A1A24",
        ["LunaText"] = "#EFEDF7",
        ["LunaTextDim"] = "#A9A7BC",
        ["LunaTextMuted"] = "#6E6E80",
        ["LunaAccent"] = "#6C5CE7",
        ["LunaAccentHover"] = "#7C6DF0",
        ["LunaAccentSoft"] = "#1B1630",
        ["LunaNavActive"] = "#1A1834",
        ["LunaCover"] = "#1A1A26",
    };

    private static readonly Dictionary<string, string> LightLuna = new()
    {
        ["LunaBg"] = "#F5F5FA",
        ["LunaSide"] = "#FFFFFF",
        ["LunaCard"] = "#FFFFFF",
        ["LunaCardHover"] = "#F1F0FA",
        ["LunaTint"] = "#FAFAFE",
        ["LunaBorder"] = "#E2E1EF",
        ["LunaBorderSoft"] = "#EEEDF6",
        ["LunaText"] = "#1B1A26",
        ["LunaTextDim"] = "#55536A",
        ["LunaTextMuted"] = "#8A88A0",
        ["LunaAccent"] = "#6C5CE7",
        ["LunaAccentHover"] = "#5B4BD6",
        ["LunaAccentSoft"] = "#EFEDFF",
        ["LunaNavActive"] = "#EEECFF",
        ["LunaCover"] = "#EDECF5",
    };

    /// <summary>Arc 控件的语义色，两种主题都给一份，保证任意时刻外观完整。</summary>
    private static readonly Dictionary<string, string> DarkArc = new()
    {
        ["Background"] = "#0A0A0E",
        ["Surface"] = "#141420",
        ["SurfaceRaised"] = "#181826",
        ["SurfaceMuted"] = "#101017",
        ["Foreground"] = "#EFEDF7",
        ["TextSecondary"] = "#A9A7BC",
        ["TextMuted"] = "#71718A",
        ["Border"] = "#232332",
        ["BorderSubtle"] = "#1A1A24",
        ["BorderStrong"] = "#33334A",
        ["ControlGlyph"] = "#0A0A0E",
        ["ControlTrack"] = "#2A2A3C",
        ["ControlTrackHover"] = "#34344A",
        ["ControlThumb"] = "#EFEDF7",
        ["ControlThumbOn"] = "#FFFFFF",
        ["ControlFill"] = "#1B1B29",
        ["FocusRing"] = "#766C5CE7",
    };

    private static readonly Dictionary<string, string> LightArc = new()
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
        ["ControlGlyph"] = "#1B1A26",
        ["ControlTrack"] = "#E4E3F0",
        ["ControlTrackHover"] = "#DBDAE9",
        ["ControlThumb"] = "#FFFFFF",
        ["ControlThumbOn"] = "#FFFFFF",
        ["ControlFill"] = "#F1F0FA",
        ["FocusRing"] = "#766C5CE7",
    };

    public static void Apply(bool dark)
    {
        if (Application.Current is not { } app)
            return;

        Paint(app, dark ? DarkLuna : LightLuna);
        ApplyArc(dark);
    }

    /// <summary>
    /// Arc 控件的外观交给 Arc 自己的主题引擎：只切 appearance + accent，再把 Luna 的语义色作为
    /// token 覆盖交上去。这样没被我们点名的令牌（输入框底、状态色、阴影……）也会按当前外观重算。
    /// </summary>
    private static void ApplyArc(bool dark)
    {
        var overrides = dark ? DarkArc : LightArc;

        ArcTheme.Apply(theme =>
        {
            theme.Appearance(dark ? ArcAppearance.Dark : ArcAppearance.Light)
                 .Accent(Color.Parse(dark ? DarkLuna["LunaAccent"] : LightLuna["LunaAccent"]))
                 // 桌面信息密度：控件 28/34/40 高、圆角收一档，默认尺寸偏大。
                 .Compact();

            foreach (var pair in overrides)
                theme.Token(pair.Key, pair.Value);
        });
    }

    private static void Paint(Application app, Dictionary<string, string> palette)
    {
        foreach (var pair in palette)
        {
            if (app.Resources[pair.Key] is SolidColorBrush { } existing && existing.Color == Color.Parse(pair.Value))
                continue;

            var brush = new SolidColorBrush(Color.Parse(pair.Value));

            // Arc 的语义色住在合并进来的主题字典里，要就地改，控件才会收到变更通知。
            var hit = false;
            foreach (var dictionary in app.Resources.MergedDictionaries)
            {
                if (dictionary is not ResourceDictionary { } rd || !rd.ContainsKey(pair.Key))
                    continue;
                rd[pair.Key] = brush;
                hit = true;
            }

            if (!hit)
                app.Resources[pair.Key] = brush;
        }
    }
}
