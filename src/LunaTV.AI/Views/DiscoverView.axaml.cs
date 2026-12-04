using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using LunaTV.AI.Models;
using LunaTV.AI.ViewModels;

namespace LunaTV.AI.Views;

/// <summary>发现页：搜索框、语音输入、结果卡片、翻页。</summary>
public partial class DiscoverView : UserControl
{
    private MainViewModel? _viewModel;

    public DiscoverView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Rebind();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void Rebind()
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelChanged;

        _viewModel = DataContext as MainViewModel;

        if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelChanged;
    }

    /// <summary>翻页后回到列表顶部，不然还停在上一页滚动的位置。</summary>
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.PageIndex))
            this.FindControl<ScrollViewer>("ResultScroll")?.ScrollToHome();
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm)
            vm.SearchCommand.Execute(null);
    }

    private void OnVoiceClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.VoiceSearchCommand.Execute(null);
    }

    private void OnSuggestionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control && control.Tag is string text && DataContext is MainViewModel vm)
            vm.UseSuggestionCommand.Execute(text);
    }

    private void OnRecentSearchClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control && control.Tag is string text && DataContext is MainViewModel vm)
            vm.UseRecentSearchCommand.Execute(text);
    }

    /// <summary>点卡片 → 主界面切到这部片的详情页。</summary>
    private void OnMoviePressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.Tag is Movie movie && DataContext is MainViewModel vm)
        {
            e.Handled = true;
            vm.OpenDetailCommand.Execute(movie);
        }
    }
}
