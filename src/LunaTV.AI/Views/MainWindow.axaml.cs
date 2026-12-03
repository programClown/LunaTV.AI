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
    /// <summary>最近一次指针按下时间：ThemeSwitcher 初始化时也会抛「切换请求」，只认真正的点击。</summary>
    private DateTime _lastPointerDown;

    /// <summary>刚切过一次主题的静默期，避免控件因 Appearance 变化再抛一次把主题翻回去。</summary>
    private DateTime _themeGateUntil;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.Services.GetRequiredService<MainViewModel>();

        AddHandler(
            Avalonia.Input.InputElement.PointerPressedEvent,
            (_, _) => _lastPointerDown = DateTime.UtcNow,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);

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

    /// <summary>Arc 的 ThemeSwitcher 只负责交互，配色仍走 LunaPalette 那套令牌。</summary>
    private void OnThemeChangeRequested(object? sender, TKCode.Arc.ThemeSwitcherChangeRequestedEventArgs e)
    {
        e.Handled = true;

        // 没有刚落下的点击就当作控件自身的初始化请求，忽略，避免启动时把主题翻成浅色。
        var now = DateTime.UtcNow;
        if (now < _themeGateUntil) return;
        if ((now - _lastPointerDown).TotalMilliseconds > 700) return;

        _themeGateUntil = now.AddMilliseconds(600);

        if (DataContext is MainViewModel vm)
            vm.ToggleThemeCommand.Execute(null);
    }
}
