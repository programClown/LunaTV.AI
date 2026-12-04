using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using LunaTV.AI.Models;
using LunaTV.AI.ViewModels;

namespace LunaTV.AI.Views;

/// <summary>影片详情页：封面、参数、简介、剧集列表，以及播放 / 下载入口。</summary>
public partial class MovieDetailView : UserControl
{
    public MovieDetailView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>点某一集：只是选中，播放 / 下载由上方按钮触发。</summary>
    private void OnEpisodeSelected(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { Tag: EpisodeItem episode } && DataContext is MainViewModel vm)
        {
            e.Handled = true;
            vm.SelectedEpisode = episode;
        }
    }

    /// <summary>点同名源：切换线路并保留当前集数位置。</summary>
    private void OnSourceSelected(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { Tag: MovieSourceOption option } && DataContext is MainViewModel vm)
        {
            e.Handled = true;
            vm.SelectedSourceOption = option;
        }
    }
}
