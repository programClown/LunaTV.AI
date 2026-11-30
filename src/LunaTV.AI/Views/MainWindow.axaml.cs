using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using LunaTV.AI.Models;
using LunaTV.AI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using TKCode.Arc;

namespace LunaTV.AI.Views;

public partial class MainWindow : ArcWindow
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.Services.GetRequiredService<MainViewModel>();
        Loaded += async (_, _) =>
        {
            if (DataContext is MainViewModel vm) await vm.InitializeAsync();
        };
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm)
            vm.SearchCommand.Execute(null);
    }

    private void OnMoviePressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.Tag is Movie movie && DataContext is MainViewModel vm)
            vm.PlayMovieCommand.Execute(movie);
    }

    private void OnHistoryPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.Tag is HistoryItem item && DataContext is MainViewModel vm)
            vm.PlayHistoryCommand.Execute(item);
    }

    private void OnSuggestionClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is Control control && control.Tag is string text && DataContext is MainViewModel vm)
            vm.UseSuggestionCommand.Execute(text);
    }
}
