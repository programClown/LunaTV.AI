using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using LunaTV.AI.Interop;
using LunaTV.AI.Services;
using LunaTV.AI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LunaTV.AI.Views;

public partial class MainWindow : TKCode.Arc.ArcWindow
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.Services.GetRequiredService<MainViewModel>();

        Loaded += async (_, _) =>
        {
            if (DataContext is MainViewModel vm)
                await vm.InitializeAsync();
        };

        Closed += (_, _) => App.Services.GetRequiredService<DownloadService>().Shutdown();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        // 标题栏整条是系统拖动区，这里单独把主题按钮那块让回 Avalonia。
        ClientHitTest.Attach(this, ThemeButtonZone);
    }

    /// <summary>标题栏主题按钮在窗口坐标系里的矩形（逻辑像素）。</summary>
    private Rect? ThemeButtonZone()
    {
        if (this.FindControl<Control>("ThemeButton") is not { } button) return null;
        if (!button.IsEffectivelyVisible) return null;

        var size = button.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0) return null;

        double x = 0, y = 0;
        Visual? cursor = button;
        while (cursor is not null and not TopLevel)
        {
            x += cursor.Bounds.X;
            y += cursor.Bounds.Y;
            cursor = cursor.GetVisualParent();
        }

        return new Rect(x, y, size.Width, size.Height);
    }
}
