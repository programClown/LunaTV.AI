using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using LunaTV.AI.Storage.Models;
using LunaTV.AI.ViewModels;

namespace LunaTV.AI.Views;

/// <summary>播放记录页。</summary>
public partial class HistoryView : UserControl
{
    public HistoryView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnHistoryPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.Tag is HistoryItem item && DataContext is MainViewModel vm)
            vm.PlayHistoryCommand.Execute(item);
    }
}
