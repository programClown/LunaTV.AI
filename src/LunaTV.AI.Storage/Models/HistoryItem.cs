using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Storage.Models;

/// <summary>一条播放记录，落在 SQLite 的 <c>history</c> 表里。</summary>
public partial class HistoryItem : ObservableObject
{
    [ObservableProperty] private string _id = string.Empty;
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _coverUrl = string.Empty;
    [ObservableProperty] private string _playUrl = string.Empty;
    [ObservableProperty] private int _year;

    /// <summary>分类/类型名，例如「电影」「电视剧」「短剧」。</summary>
    [ObservableProperty] private string _genre = string.Empty;

    /// <summary>来源站点名称，用于展示。</summary>
    [ObservableProperty] private string _source = string.Empty;

    [ObservableProperty] private DateTime _watchedAt = DateTime.Now;

    /// <summary>已播放进度 0~1，由播放器回传。</summary>
    [ObservableProperty] private double _progress;

    /// <summary>已播放秒数，用于续播。</summary>
    [ObservableProperty] private double _positionSeconds;

    /// <summary>总时长秒数，未知为 0。</summary>
    [ObservableProperty] private double _durationSeconds;

    /// <summary>上次观看时的音量（0~100）。</summary>
    [ObservableProperty] private double _volume = 100;

    /// <summary>上次观看时是否静音。</summary>
    [ObservableProperty] private bool _isMuted;

    /// <summary>成人内容标记，界面按设置决定是否展示。</summary>
    [ObservableProperty] private bool _isAdult;

    /// <summary>进度条用的百分比 0~100。</summary>
    [JsonIgnore]
    public double ProgressPercent => Math.Clamp(Progress, 0, 1) * 100;

    partial void OnProgressChanged(double value) => OnPropertyChanged(nameof(ProgressPercent));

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

    /// <summary>「上次看到 12:34」之类的续播提示。</summary>
    [JsonIgnore]
    public string ResumeText =>
        PositionSeconds > 5 && DurationSeconds > 0
            ? $"上次看到 {TimeSpan.FromSeconds(PositionSeconds):mm\\:ss} / {TimeSpan.FromSeconds(DurationSeconds):mm\\:ss}"
            : string.Empty;
}
