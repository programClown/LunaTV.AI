using System;

namespace LunaTV.AI.Models;

/// <summary>
/// 播放器对外广播的一次播放状态快照。
/// 播放器本身不依赖任何存储实现，界面 / 上层拿到这个对象后自行入库。
/// </summary>
public sealed record PlaybackSnapshot
{
    /// <summary>片源唯一标识（来自影片源的 id）。</summary>
    public string MediaId { get; init; } = string.Empty;

    /// <summary>片名。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>当前播放地址。</summary>
    public string MediaUrl { get; init; } = string.Empty;

    /// <summary>已播放秒数。</summary>
    public double PositionSeconds { get; init; }

    /// <summary>总时长秒数，未知时为 0。</summary>
    public double DurationSeconds { get; init; }

    /// <summary>播放进度 0~1，时长未知时为 0。</summary>
    public double Progress { get; init; }

    /// <summary>音量 0~100。</summary>
    public double Volume { get; init; }

    /// <summary>是否静音。</summary>
    public bool IsMuted { get; init; }

    /// <summary>是否暂停。</summary>
    public bool IsPaused { get; init; }

    /// <summary>是否已播完（自然结束）。</summary>
    public bool IsCompleted { get; init; }

    /// <summary>倍速。</summary>
    public double Speed { get; init; } = 1;

    /// <summary>快照时间，落库时作为更新时间。</summary>
    public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.Now;
}
