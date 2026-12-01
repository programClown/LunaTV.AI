using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace LunaTV.AI.Controls;

/// <summary>
/// 网络封面：共享 HttpClient + 内存缓存 + 并发闸门。加载期间保持模板里的渐变色块占位，
/// 取不到封面就维持占位，不弹错、不闪白。
/// </summary>
public sealed class RemoteImage : Image
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly ConcurrentDictionary<string, Bitmap> Cache = new();
    private static readonly ConcurrentDictionary<string, byte> InFlight = new();
    private static readonly SemaphoreSlim Gate = new(6);

    /// <summary>封面地址；为空或加载中时 <see cref="Image.Source"/> 保持为空。</summary>
    public static readonly StyledProperty<string?> SourceUriProperty =
        AvaloniaProperty.Register<RemoteImage, string?>(nameof(SourceUri));

    public string? SourceUri
    {
        get => GetValue(SourceUriProperty);
        set => SetValue(SourceUriProperty, value);
    }

    static RemoteImage()
    {
        SourceUriProperty.Changed.AddClassHandler<RemoteImage>((image, _) => image.Resolve());
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Resolve();
    }

    private void Resolve()
    {
        var uri = SourceUri;
        if (string.IsNullOrWhiteSpace(uri))
        {
            Source = null;
            return;
        }

        if (Cache.TryGetValue(uri, out var cached))
        {
            Source = cached;
            return;
        }

        _ = FetchAsync(uri);
    }

    private async Task FetchAsync(string uri)
    {
        if (!InFlight.TryAdd(uri, 0)) return;

        try
        {
            await Gate.WaitAsync();
            try
            {
                var bitmap = await DownloadAsync(uri);
                if (bitmap is null) return;

                // 粗粒度上限：缓存只为了避免同页反复下载，满了整体丢弃即可。
                if (Cache.Count > 256) Cache.Clear();
                Cache[uri] = bitmap;

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (SourceUri == uri) Source = bitmap;
                });
            }
            finally
            {
                Gate.Release();
            }
        }
        catch
        {
            // 封面属于锦上添花，失败就留占位。
        }
        finally
        {
            InFlight.TryRemove(uri, out _);
        }
    }

    /// <summary>豆瓣海报站有防盗链，先带 Referer 试高清图，失败退回原始地址。</summary>
    private static async Task<Bitmap?> DownloadAsync(string uri)
    {
        var candidates = new List<string>(2);
        if (uri.Contains("/s_ratio_poster/", StringComparison.Ordinal))
            candidates.Add(uri.Replace("/s_ratio_poster/", "/l_ratio_poster/", StringComparison.Ordinal));
        candidates.Add(uri);

        foreach (var candidate in candidates)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, candidate);
                if (candidate.Contains("doubanio.com", StringComparison.Ordinal))
                    request.Headers.Referrer = new Uri("https://movie.douban.com/");

                using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                if (!response.IsSuccessStatusCode) continue;

                // 必须落在可回退的缓冲里：网络流不可 Seek，Avalonia 解码器会因为取不到长度而失败。
                var bytes = await response.Content.ReadAsByteArrayAsync();
                if (bytes.Length == 0) continue;
                return new Bitmap(new MemoryStream(bytes));
            }
            catch
            {
                // 试下一个候选地址。
            }
        }

        return null;
    }

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(8),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120 Safari/537.36");
        return client;
    }
}
