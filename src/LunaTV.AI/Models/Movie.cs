using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Models;

/// <summary>
/// 影片数据模型。字段与「自定义 API 源」的映射配置一一对应，
/// 映射不到的可选字段留空即可，界面会自动降级显示。
/// </summary>
public partial class Movie : ObservableObject
{
    [ObservableProperty] private string _id = Guid.NewGuid().ToString("N");
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _coverUrl = string.Empty;
    [ObservableProperty] private string _playUrl = string.Empty;
    [ObservableProperty] private int _year;
    [ObservableProperty] private double _rating;
    [ObservableProperty] private string _genre = string.Empty;
    [ObservableProperty] private string _director = string.Empty;
    [ObservableProperty] private int _duration;
    [ObservableProperty] private string _source = string.Empty;
}
