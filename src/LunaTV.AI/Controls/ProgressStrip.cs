using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LunaTV.AI.Controls;

/// <summary>
/// 极简进度条：轨道 + 填充两条圆角矩形，颜色由外部传 Luna 令牌，
/// 不依赖 Arc / Fluent 模板，运行期切换主题也能即时跟随。
/// </summary>
public sealed class ProgressStrip : Control
{
    public static readonly StyledProperty<double> PercentProperty =
        AvaloniaProperty.Register<ProgressStrip, double>(nameof(Percent));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<ProgressStrip, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> FillBrushProperty =
        AvaloniaProperty.Register<ProgressStrip, IBrush?>(nameof(FillBrush));

    static ProgressStrip()
    {
        AffectsRender<ProgressStrip>(PercentProperty, TrackBrushProperty, FillBrushProperty);
    }

    /// <summary>进度百分比，0–100。</summary>
    public double Percent
    {
        get => GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush? FillBrush
    {
        get => GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width <= 0 || height <= 0) return;

        var radius = height / 2;
        context.DrawRectangle(TrackBrush, null, new RoundedRect(new Rect(0, 0, width, height), radius));

        var ratio = Math.Clamp(Percent, 0, 100) / 100;
        if (ratio <= 0) return;

        var fillWidth = Math.Max(height, width * ratio);
        context.DrawRectangle(FillBrush, null, new RoundedRect(new Rect(0, 0, fillWidth, height), radius));
    }
}
