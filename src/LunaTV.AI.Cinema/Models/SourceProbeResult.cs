namespace LunaTV.AI.Cinema.Models;

/// <summary>一次源探活的结果。</summary>
public sealed record SourceProbeResult(
    string SourceKey,
    string SourceName,
    bool Ok,
    int ItemCount,
    TimeSpan Elapsed,
    string? Error)
{
    public string Summary => Ok
        ? $"{Elapsed.TotalMilliseconds:0} ms · {ItemCount} 条"
        : $"失败 · {Error}";
}
