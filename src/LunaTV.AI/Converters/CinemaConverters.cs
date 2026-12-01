using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Converters;

/// <summary>根据片名生成稳定的「海报底色」渐变，没有真实封面时充当占位视觉。</summary>
public sealed class CoverBrushConverter : IValueConverter
{
    public static readonly CoverBrushConverter Instance = new();

    private static readonly (string A, string B)[] Palettes =
    [
        ("#3B2A6B", "#1C1B33"),
        ("#123C4F", "#0E1B26"),
        ("#5A1F3D", "#241021"),
        ("#4A3418", "#20180D"),
        ("#1F4A3A", "#0E1F1A"),
        ("#2A3F6B", "#131A2E")
    ];

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var seed = value switch
        {
            Movie m => m.Title,
            HistoryItem h => h.Title,
            string s => s,
            _ => string.Empty
        } ?? string.Empty;

        var hash = 0;
        foreach (var c in seed) hash = (hash * 31 + c) & 0x7FFFFFFF;
        var (a, b) = Palettes[hash % Palettes.Length];

        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse(a), 0),
                new GradientStop(Color.Parse(b), 1)
            }
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>片名首字，作为占位海报上的大字。</summary>
public sealed class InitialsConverter : IValueConverter
{
    public static readonly InitialsConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var title = value switch
        {
            Movie m => m.Title,
            HistoryItem h => h.Title,
            string s => s,
            _ => string.Empty
        } ?? string.Empty;

        if (title.Length == 0) return "?";
        // 中文取首字，英文/数字取前两位
        return char.IsLetter(title[0]) && title[0] < 128
            ? title[..Math.Min(2, title.Length)].ToUpperInvariant()
            : title[..1];
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>把播放时间变成「刚刚 / 12 分钟前 / 昨天 21:30 / 11-27」。</summary>
public sealed class RelativeTimeConverter : IValueConverter
{
    public static readonly RelativeTimeConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DateTime time) return string.Empty;

        var delta = DateTime.Now - time;
        if (delta < TimeSpan.FromMinutes(1)) return "刚刚";
        if (delta < TimeSpan.FromHours(1)) return $"{(int)delta.TotalMinutes} 分钟前";
        if (time.Date == DateTime.Today) return $"今天 {time:HH:mm}";
        if (time.Date == DateTime.Today.AddDays(-1)) return $"昨天 {time:HH:mm}";
        if (delta < TimeSpan.FromDays(7)) return $"{time:ddd} {time:HH:mm}".Replace("周", "周");
        return time.ToString("MM-dd");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>年份为 0 时不显示。</summary>
public sealed class YearConverter : IValueConverter
{
    public static readonly YearConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is int y && y > 0 ? y.ToString() : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
