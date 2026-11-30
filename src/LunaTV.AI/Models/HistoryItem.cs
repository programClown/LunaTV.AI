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

    /// <summary>已播放进度 0~1，由播放器回传。</summary>
    [ObservableProperty] private double _progress;

    /// <summary>已播放秒数，用于续播。</summary>
    [ObservableProperty] private double _positionSeconds;

    /// <summary>总时长秒数，未知为 0。</summary>
    [ObservableProperty] private double _durationSeconds;

    /// <summary>上次观看时的音量（0~100），由播放器回传。</summary>
    [ObservableProperty] private double _volume = 100;

    /// <summary>上次观看时是否静音。</summary>
    [ObservableProperty] private bool _isMuted;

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
