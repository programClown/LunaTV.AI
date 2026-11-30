using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Models;

/// <summary>一条播放记录，持久化到 %AppData%\LunaTV.AI\history.json。</summary>
public partial class HistoryItem : ObservableObject
{
    [ObservableProperty] private string _id = string.Empty;
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _coverUrl = string.Empty;
    [ObservableProperty] private string _playUrl = string.Empty;
    [ObservableProperty] private int _year;
    [ObservableProperty] private string _genre = string.Empty;
    [ObservableProperty] private DateTime _watchedAt = DateTime.Now;

    /// <summary>已播放进度。外部播放器无法回读，先记 0，接入进度回传后使用。</summary>
    [ObservableProperty] private double _progress;

    [JsonIgnore]
    public string Subtitle
    {
        get
        {
            var parts = new List<string>(2);
            if (Year > 0) parts.Add(Year.ToString());
            if (!string.IsNullOrWhiteSpace(Genre)) parts.Add(Genre);
            return string.Join(" · ", parts);
        }
    }
}
