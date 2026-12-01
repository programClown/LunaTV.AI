using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LunaTV.AI.Storage;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Services;

/// <summary>下载器的可执行文件位置。</summary>
public sealed record DownloaderTools(string Executable, string FfmpegDirectory)
{
    public string Ffmpeg => Path.Combine(FfmpegDirectory, "ffmpeg.exe");
}

/// <summary>运行中的一次下载。字段直接从 N_m3u8DL-RE 的输出里解析。</summary>
public sealed class DownloadJob
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Source { get; init; }
    public required string PlayUrl { get; init; }
    public required string SaveDirectory { get; init; }
    public required string SaveName { get; init; }

    public DownloadStatus Status { get; set; } = DownloadStatus.Queued;
    public double Progress { get; set; }
    public long DownloadedBytes { get; set; }
    public long TotalBytes { get; set; }
    public string SpeedText { get; set; } = string.Empty;
    public string DetailText { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public string Error { get; set; } = string.Empty;
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public Process? Process { get; set; }

    public DownloadRecord ToRecord() => new()
    {
        Id = Id,
        Title = Title,
        Source = Source,
        PlayUrl = PlayUrl,
        OutputPath = OutputPath,
        Status = Status,
        Progress = Progress,
        DownloadedBytes = DownloadedBytes,
        TotalBytes = TotalBytes,
        SpeedText = SpeedText,
        DetailText = DetailText,
        Error = Error,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };

    public static DownloadJob FromRecord(DownloadRecord record, string saveDirectory, string saveName) => new()
    {
        Id = record.Id,
        Title = record.Title,
        Source = record.Source,
        PlayUrl = record.PlayUrl,
        SaveDirectory = saveDirectory,
        SaveName = saveName,
        Status = record.Status,
        Progress = record.Progress,
        DownloadedBytes = record.DownloadedBytes,
        TotalBytes = record.TotalBytes,
        SpeedText = record.SpeedText,
        DetailText = record.DetailText,
        OutputPath = record.OutputPath,
        Error = record.Error,
        CreatedAt = record.CreatedAt,
        UpdatedAt = record.UpdatedAt
    };
}

/// <summary>
/// 下载调度：维护队列、按并发上限拉起 N_m3u8DL-RE 子进程、解析它的进度行，
/// 每次变化都通过 <see cref="Changed"/> 抛给界面，并节流写库。
/// </summary>
public sealed class DownloadService
{
    private static readonly Regex SegmentRegex = new(@"(\d+)/(\d+)\s+([\d.]+)%", RegexOptions.Compiled);
    private static readonly Regex SpeedRegex = new(@"([\d.]+(?:[KMGT])?Bps)", RegexOptions.Compiled);
    private static readonly Regex SizeRegex = new(@"([\d.]+[KMGT]?B)\s*/\s*([\d.]+[KMGT]?B)", RegexOptions.Compiled);
    private static readonly Regex ByteRegex = new(@"([\d.]+)([KMGT]?)B", RegexOptions.Compiled);

    private readonly IDownloadStore _store;
    private readonly IConfigStore _configStore;
    private readonly List<DownloadJob> _jobs = [];
    private readonly object _gate = new();

    // 并发位：自己数活跃任务，而不是用固定容量的 SemaphoreSlim，
    // 这样把上限调低能立刻生效（SemaphoreSlim 发出去的位收不回来）。
    private readonly object _slotGate = new();
    private readonly SemaphoreSlim _wakeup = new(0);
    private int _active;
    private bool _loaded;

    public DownloadService(IDownloadStore store, IConfigStore configStore)
    {
        _store = store;
        _configStore = configStore;
    }

    /// <summary>任何任务的状态变化都会触发；参数是快照列表。</summary>
    public event Action<IReadOnlyList<DownloadJob>>? Changed;

    /// <summary>同时下载上限，1~5。</summary>
    public int MaxConcurrency { get; private set; } = 5;

    public IReadOnlyList<DownloadJob> Jobs
    {
        get
        {
            lock (_gate)
            {
                return _jobs.OrderByDescending(j => j.CreatedAt).ToList();
            }
        }
    }

    public int ActiveCount => Jobs.Count(j => j.Status == DownloadStatus.Running);

    public void SetMaxConcurrency(int value)
    {
        var clamped = Math.Clamp(value, 1, 5);
        var delta = clamped - MaxConcurrency;
        MaxConcurrency = clamped;

        // 调低只影响还在排队的任务，正在跑的不打断；调高立刻多放几个位。
        if (delta > 0) _wakeup.Release(delta);
    }

    /// <summary>拿一个并发位，满了就等着别的任务放位。</summary>
    private async Task AcquireSlotAsync()
    {
        while (true)
        {
            lock (_slotGate)
            {
                if (_active < MaxConcurrency)
                {
                    _active++;
                    return;
                }
            }

            await _wakeup.WaitAsync().ConfigureAwait(false);
        }
    }

    private void ReleaseSlot()
    {
        lock (_slotGate)
        {
            if (_active > 0) _active--;
        }

        _wakeup.Release();
    }

    /// <summary>启动时载入历史；上次没跑完的任务标为中断。只做一次，重复调用会打断正在跑的界面绑定。</summary>
    public async Task LoadAsync(AppConfig config)
    {
        if (_loaded) return;

        var records = await _store.LoadAsync().ConfigureAwait(false);
        var directory = ResolveDirectory(config);

        lock (_gate)
        {
            if (_loaded) return;

            _jobs.Clear();
            foreach (var record in records)
            {
                var job = DownloadJob.FromRecord(record, directory, Sanitize(record.Title));

                if (job.Status == DownloadStatus.Running)
                {
                    job.Status = DownloadStatus.Failed;
                    job.Error = "上次退出时未完成，可重试";
                }

                _jobs.Add(job);
            }

            _loaded = true;
        }

        Notify();
    }

    /// <summary>把一条链接加入队列并立即尝试开始；同一地址已在排队/下载中时直接返回它。</summary>
    public DownloadJob Enqueue(string title, string source, string playUrl, AppConfig config)
    {
        var url = playUrl.Trim();

        lock (_gate)
        {
            var running = _jobs.FirstOrDefault(j =>
                j.PlayUrl == url && j.Status is DownloadStatus.Queued or DownloadStatus.Running);

            if (running is not null) return running;
        }

        var directory = ResolveDirectory(config);
        var named = string.IsNullOrWhiteSpace(title) ? NameFromUrl(playUrl) : title.Trim();

        var job = new DownloadJob
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Title = named,
            Source = string.IsNullOrWhiteSpace(source) ? "手动链接" : source.Trim(),
            PlayUrl = playUrl.Trim(),
            SaveDirectory = directory,
            SaveName = Sanitize(named)
        };

        lock (_gate) _jobs.Add(job);
        Notify();

        _ = _store.SaveAsync(job.ToRecord());
        _ = StartAsync(job, config);

        return job;
    }

    public void Cancel(string id)
    {
        var job = Find(id);
        if (job is null) return;

        if (job.Status == DownloadStatus.Running)
        {
            Kill(job);
            job.Status = DownloadStatus.Canceled;
            job.SpeedText = string.Empty;
            Touch(job);
            return;
        }

        if (job.Status == DownloadStatus.Queued)
        {
            job.Status = DownloadStatus.Canceled;
            Touch(job);
        }
    }

    /// <summary>把失败/取消的任务重新排队。</summary>
    public Task RetryAsync(string id, AppConfig config)
    {
        var job = Find(id);
        if (job is null || job.Status == DownloadStatus.Running) return Task.CompletedTask;

        job.Status = DownloadStatus.Queued;
        job.Progress = 0;
        job.DownloadedBytes = 0;
        job.TotalBytes = 0;
        job.DetailText = string.Empty;
        job.SpeedText = string.Empty;
        job.Error = string.Empty;
        Touch(job);

        // 不 await：任务可能要跑很久，界面不该被它顶住。
        _ = StartAsync(job, config);
        return Task.CompletedTask;
    }

    public async Task RemoveAsync(string id)
    {
        DownloadJob? job;
        lock (_gate)
        {
            job = _jobs.FirstOrDefault(j => j.Id == id);
            if (job is null) return;
            if (job.Status == DownloadStatus.Running) Kill(job);
            _jobs.Remove(job);
        }

        await _store.RemoveAsync(id).ConfigureAwait(false);
        Notify();
    }

    public async Task ClearFinishedAsync()    {
        List<DownloadJob> finished;
        lock (_gate)
        {
            finished = _jobs.Where(j => j.Status is DownloadStatus.Completed or DownloadStatus.Failed or DownloadStatus.Canceled).ToList();
            foreach (var job in finished) _jobs.Remove(job);
        }

        if (finished.Count > 0)
        {
            await _store.ClearFinishedAsync().ConfigureAwait(false);
            Notify();
        }
    }

    /// <summary>软件退出时把还在跑的子进程一起收掉，别留孤儿进程继续占带宽。</summary>
    public void Shutdown()
    {
        List<DownloadJob> running;
        lock (_gate)
        {
            running = _jobs.Where(j => j.Status == DownloadStatus.Running).ToList();

            foreach (var job in running)
            {
                Kill(job);
                job.Status = DownloadStatus.Canceled;
                job.Error = "软件退出，已中断，可重试";
                job.SpeedText = string.Empty;
            }
        }

        foreach (var job in running)
        {
            _store.SaveAsync(job.ToRecord()).GetAwaiter().GetResult();
        }
    }

    /// <summary>打开成品所在目录。</summary>
    public void OpenFolder(string id)
    {
        var job = Find(id);
        if (job is null) return;

        var target = Directory.Exists(job.SaveDirectory) ? job.SaveDirectory : null;
        if (target is null) return;

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
        }
        catch (Exception)
        {
            // 打不开目录不算故障，忽略即可。
        }
    }

    /// <summary>默认保存目录：配置优先，否则 %USERPROFILE%\Videos\LunaTV。</summary>
    public static string ResolveDirectory(AppConfig config)
    {
        var configured = config.DownloadDirectory?.Trim();
        if (!string.IsNullOrWhiteSpace(configured)) return Ensure(configured);

        var videos = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "LunaTV");
        return Ensure(videos);

        static string Ensure(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception)
            {
                // 目录建不出来就让下载器自己报错，界面能显示原因。
            }

            return path;
        }
    }

    /// <summary>探测 N_m3u8DL-RE 与 ffmpeg：配置 → 运行目录 → 仓库 tools\win64。</summary>
    public static DownloaderTools? LocateTools(AppConfig config)
    {
        var configured = config.DownloadToolPath?.Trim();
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return new DownloaderTools(configured, Path.GetDirectoryName(configured)!);
        }

        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "win64"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "tools", "win64"))
        };

        foreach (var directory in candidates)
        {
            var exe = Path.Combine(directory, "N_m3u8DL-RE.exe");
            if (File.Exists(exe)) return new DownloaderTools(exe, directory);
        }

        return null;
    }

    // ---------------- 内部 ----------------

    /// <summary>排队起一个任务：占住一个并发位，直到子进程结束才释放。</summary>
    private async Task StartAsync(DownloadJob job, AppConfig config)
    {
        if (job.Status != DownloadStatus.Queued) return;

        await AcquireSlotAsync();

        try
        {
            if (job.Status != DownloadStatus.Queued) return;

            var tools = LocateTools(config);
            if (tools is null)
            {
                Fail(job, "找不到 N_m3u8DL-RE.exe，请在设置里填写下载工具路径。");
                return;
            }

            Directory.CreateDirectory(job.SaveDirectory);

            var info = new ProcessStartInfo(tools.Executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = job.SaveDirectory
            };

            foreach (var argument in BuildArguments(job, tools)) info.ArgumentList.Add(argument);

            var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var process = new Process { StartInfo = info, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => OnLine(job, e.Data);
            process.ErrorDataReceived += (_, e) => OnLine(job, e.Data);
            process.Exited += (_, _) => finished.TrySetResult(true);

            job.Process = process;
            job.Status = DownloadStatus.Running;
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            Touch(job);

            await finished.Task.ConfigureAwait(false);
            Complete(job, process);
        }
        catch (Exception ex)
        {
            Fail(job, ex.Message);
        }
        finally
        {
            ReleaseSlot();
        }
    }

    private List<string> BuildArguments(DownloadJob job, DownloaderTools tools)
    {
        // 每个任务独立临时目录，多个任务同时跑时互不清理对方的中间文件。
        var temp = Path.Combine(job.SaveDirectory, ".tmp", job.Id);

        return
        [
            job.PlayUrl,
            "--save-dir", job.SaveDirectory,
            "--save-name", job.SaveName,
            "--tmp-dir", temp,
            "--ffmpeg-binary-path", tools.Ffmpeg,
            "--thread-count", "8",
            "--download-retry-count", "3",
            "--auto-select",
            "-M", "format=mp4",
            "--del-after-done",
            "--no-ansi-color",
            "--ui-language", "zh-CN"
        ];
    }

    private void OnLine(DownloadJob job, string? line)
    {
        if (string.IsNullOrEmpty(line)) return;

        // 同一个输出行里可能有多段进度（\r 覆盖），只看最后一段。
        var tail = line.Split('\r')[^1];

        var segment = SegmentRegex.Match(tail);
        var speed = SpeedRegex.Match(line);
        var size = SizeRegex.Match(line);

        var changed = false;

        if (segment.Success)
        {
            var done = int.Parse(segment.Groups[1].Value, CultureInfo.InvariantCulture);
            var total = int.Parse(segment.Groups[2].Value, CultureInfo.InvariantCulture);
            var percent = double.Parse(segment.Groups[3].Value, CultureInfo.InvariantCulture);

            if (total > 0 && done > 0)
            {
                job.DetailText = $"{done}/{total}";
                job.Progress = Math.Clamp(percent / 100, 0, 1);
                changed = true;
            }
        }

        if (speed.Success)
        {
            var text = speed.Groups[1].Value;
            if (!string.IsNullOrWhiteSpace(text) && !text.StartsWith('-'))
            {
                job.SpeedText = text;
                changed = true;
            }
        }

        if (size.Success)
        {
            job.DownloadedBytes = ParseBytes(size.Groups[1].Value);
            job.TotalBytes = ParseBytes(size.Groups[2].Value);
            changed = true;
        }

        if (changed)
        {
            job.UpdatedAt = DateTime.Now;
            Notify();
        }
    }

    private void Complete(DownloadJob job, Process process)
    {
        var code = process.ExitCode;
        process.Dispose();
        job.Process = null;

        CleanTemp(job);

        if (job.Status == DownloadStatus.Canceled) return;

        if (code == 0)
        {
            job.Status = DownloadStatus.Completed;
            job.Progress = 1;
            job.SpeedText = string.Empty;
            job.OutputPath = FindOutput(job);
            Touch(job);
        }
        else
        {
            Fail(job, $"下载器退出码 {code}");
        }
    }

    private static string FindOutput(DownloadJob job)
    {
        try
        {
            var files = Directory
                .EnumerateFiles(job.SaveDirectory, job.SaveName + "*")
                .Select(f => new FileInfo(f))
                .Where(f => !IsIntermediate(f.Name))
                .OrderByDescending(f => f.Extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(f => f.LastWriteTime)
                .ToList();

            return files.Count > 0 ? files[0].FullName : string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    /// <summary>下载器自己的中间产物，不能当成成品。</summary>
    private static bool IsIntermediate(string name)
    {
        var lower = name.ToLowerInvariant();

        return lower.Contains(".mux")
            || lower.Contains(".tmp")
            || lower.EndsWith(".m3u8")
            || lower.EndsWith(".json")
            || lower.EndsWith(".meta");
    }

    /// <summary>清掉这个任务自己的临时目录，磁盘别被中间分片堆满。</summary>
    private static void CleanTemp(DownloadJob job)
    {
        var temp = Path.Combine(job.SaveDirectory, ".tmp", job.Id);

        try
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
        catch (Exception)
        {
            // 文件可能还被占用，留着不影响主流程。
        }
    }

    private void Fail(DownloadJob job, string reason)
    {
        job.Status = DownloadStatus.Failed;
        job.Error = reason;
        job.SpeedText = string.Empty;
        Touch(job);
    }

    private void Touch(DownloadJob job)
    {
        job.UpdatedAt = DateTime.Now;
        Notify();
        _ = _store.SaveAsync(job.ToRecord());
    }

    private void Notify() => Changed?.Invoke(Jobs);

    private DownloadJob? Find(string id)
    {
        lock (_gate) return _jobs.FirstOrDefault(j => j.Id == id);
    }

    private static void Kill(DownloadJob job)
    {
        try
        {
            job.Process?.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
            // 进程可能已经退出。
        }
    }

    private static long ParseBytes(string text)
    {
        var match = ByteRegex.Match(text);
        if (!match.Success) return 0;

        var value = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);

        return match.Groups[2].Value switch
        {
            "K" => (long)(value * 1024),
            "M" => (long)(value * 1024 * 1024),
            "G" => (long)(value * 1024 * 1024 * 1024),
            _ => (long)value
        };
    }

    /// <summary>没填标题时，从链接里猜一个像样的名字：取 m3u8 上一级目录。</summary>
    private static string NameFromUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length >= 2) return Uri.UnescapeDataString(segments[^2]);
            if (segments.Length == 1) return Path.GetFileNameWithoutExtension(segments[0]);

            return uri.Host;
        }
        catch (Exception)
        {
            return "video";
        }
    }

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);

        foreach (var ch in name)
        {
            builder.Append(invalid.Contains(ch) ? '_' : ch);
        }

        return builder.ToString().Trim().TrimEnd('.');
    }
}
