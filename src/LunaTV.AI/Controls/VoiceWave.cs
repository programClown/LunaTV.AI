using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace LunaTV.AI.Controls;

/// <summary>语音输入时的波动条：几根竖条按正弦上下起伏，激活时才跑计时器。</summary>
public sealed class VoiceWave : Control
{
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<VoiceWave, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<VoiceWave, bool>(nameof(IsActive));

    private const int Bars = 6;
    private const double Gap = 4;

    private readonly DispatcherTimer _timer;
    private double _phase;

    static VoiceWave()
    {
        AffectsRender<VoiceWave>(FillProperty);
    }

    public VoiceWave()
    {
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(60), DispatcherPriority.Render, (_, _) =>
        {
            _phase += 0.9;
            InvalidateVisual();
        });
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty) Sync();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Sync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void Sync()
    {
        if (IsActive)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            _phase = 0;
        }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var brush = Fill;
        if (brush is null) return;

        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width <= 0 || height <= 0) return;

        var barWidth = Math.Max(2, (width - Gap * (Bars - 1)) / Bars);
        var centerY = height / 2;

        for (var i = 0; i < Bars; i++)
        {
            var amp = IsActive
                ? 0.3 + 0.7 * Math.Abs(Math.Sin(_phase + i * 0.8))
                : 0.18 + 0.12 * i / Math.Max(1, Bars - 1);
            var barHeight = Math.Max(3, height * amp);
            var x = i * (barWidth + Gap);
            context.DrawRectangle(brush, null, new Rect(x, centerY - barHeight / 2, barWidth, barHeight), barWidth / 2, barWidth / 2);
        }
    }
}
