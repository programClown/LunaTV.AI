using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace LunaTV.AI.Views;

/// <summary>设置页：Arc SettingsPage 负责分区导航，所有配置项直接编辑。</summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
