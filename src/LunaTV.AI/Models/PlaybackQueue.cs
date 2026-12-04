namespace LunaTV.AI.Models;

/// <summary>播放器队列里的一集。</summary>
public sealed record PlaybackTrack(string Title, string Url);

/// <summary>
/// 交给播放器的剧集队列。播放器在当前集自然结束后可以自己切下一集，
/// 不需要主界面再参与；MediaId 仍沿用影片 ID，历史进度不会断成多条。
/// </summary>
public sealed record PlaybackQueue(IReadOnlyList<PlaybackTrack> Tracks, int Index)
{
    public PlaybackTrack? Current => Index >= 0 && Index < Tracks.Count ? Tracks[Index] : null;

    public bool HasNext => Index >= 0 && Index < Tracks.Count - 1;

    public bool HasPrevious => Index > 0;
}
