using Avalonia.Controls;
using Avalonia.Interactivity;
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

    private void OnThemeSwitchClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.ToggleThemeCommand.Execute(null);
    }
}
