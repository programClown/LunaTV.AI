using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Models;

/// <summary>
/// 界面侧的影片模型。<see cref="Id"/> 形如 <c>源Key:影片ID</c>，可直接作为历史记录主键；
/// 播放前靠 <see cref="SourceKey"/> + <see cref="VodId"/> 回源取真实地址。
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
    [ObservableProperty] private string _actors = string.Empty;
    [ObservableProperty] private string _area = string.Empty;
    [ObservableProperty] private int _duration;
    [ObservableProperty] private string _source = string.Empty;

    /// <summary>来源在片源目录里的 Key。</summary>
    [ObservableProperty] private string _sourceKey = string.Empty;

    /// <summary>CMS 的影片 ID。</summary>
    [ObservableProperty] private string _vodId = string.Empty;

    /// <summary>是否成人内容，界面据此加标记并默认过滤。</summary>
    [ObservableProperty] private bool _isAdult;

    /// <summary>同名影片在其它片源里的记录；第一项就是当前这条。</summary>
    public ObservableCollection<MovieSourceOption> Alternatives { get; } = new();

    public bool HasAlternatives => Alternatives.Count > 1;

    /// <summary>卡片上显示的来源摘要：多源时直接告诉用户「有 3 个源可以换」。</summary>
    public string SourceSummary => Alternatives.Count > 1 ? $"{Alternatives.Count} 个源" : Source;

    /// <summary>加入一条同名来源；重复的源不重复添加。</summary>
    public void AddAlternative(MovieSourceOption option)
    {
        if (Alternatives.Any(o => string.Equals(o.Key, option.Key, StringComparison.OrdinalIgnoreCase)))
            return;

        Alternatives.Add(option);
        OnPropertyChanged(nameof(HasAlternatives));
        OnPropertyChanged(nameof(SourceSummary));
    }

    /// <summary>副标题：年份 · 类型 · 备注。</summary>
    public string Caption
    {
        get
        {
            var parts = new List<string>(3);
            if (Year > 0) parts.Add(Year.ToString());
            if (!string.IsNullOrWhiteSpace(Genre)) parts.Add(Genre);
            return string.Join(" · ", parts);
        }
    }
}
