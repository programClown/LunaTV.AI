using System.Text.Json.Serialization;

namespace LunaTV.AI.Storage.Models;

/// <summary>下载任务状态。</summary>
public enum DownloadStatus
{
    Queued,
    Running,
    Completed,
    Failed,
    Canceled
}

/// <summary>一条下载记录，持久化到 luna.db 的 downloads 表。</summary>
public sealed class DownloadRecord
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    /// <summary>来源描述，例如片源名、或"手动链接"。</summary>
    public string Source { get; set; } = string.Empty;

    public string PlayUrl { get; set; } = string.Empty;

    /// <summary>最终成品文件路径；完成前为空。</summary>
    public string OutputPath { get; set; } = string.Empty;

    public DownloadStatus Status { get; set; } = DownloadStatus.Queued;

    /// <summary>0~1。</summary>
    public double Progress { get; set; }

    public long DownloadedBytes { get; set; }

    public long TotalBytes { get; set; }

    public string SpeedText { get; set; } = string.Empty;

    /// <summary>分片进度，形如 42/134。</summary>
    public string DetailText { get; set; } = string.Empty;

    public string Error { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public bool IsFinished => Status is DownloadStatus.Completed or DownloadStatus.Failed or DownloadStatus.Canceled;
}
