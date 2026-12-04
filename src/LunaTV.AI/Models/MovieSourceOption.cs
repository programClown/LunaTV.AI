using CommunityToolkit.Mvvm.ComponentModel;

namespace LunaTV.AI.Models;

/// <summary>
/// 同名影片在某个片源里的一条记录。搜索结果按片名归并后，
/// 一部影片可能带着多个源；详情页据此换源，不必重新搜索。
/// </summary>
public sealed partial class MovieSourceOption : ObservableObject
{
    public required string SourceKey { get; init; }
    public required string VodId { get; init; }
    public required string SourceName { get; init; }
    public bool IsAdult { get; init; }

    /// <summary>是否为当前选中的线路，界面据此高亮。</summary>
    [ObservableProperty] private bool _isSelected;

    public string Label => IsAdult ? $"🔞 {SourceName}" : SourceName;

    public string Key => $"{SourceKey}:{VodId}";
}
