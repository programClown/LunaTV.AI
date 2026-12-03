using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using LunaTV.AI.ViewModels;

namespace LunaTV.AI.Views;

/// <summary>设置页面：所有配置项在主窗口里直接编辑，不弹抽屉。</summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>外观卡片里的 ThemeSwitcher 与标题栏那枚走同一条路，切完保存。</summary>
    private void OnThemeChangeRequested(object? sender, TKCode.Arc.ThemeSwitcherChangeRequestedEventArgs e)
    {
        e.Handled = true;

        if (DataContext is MainViewModel vm)
            vm.ToggleThemeCommand.Execute(null);
    }
}
