using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Bili;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="ICoverImageService"/> 的默认实现：内存 LRU 最多 256 张，磁盘缓存按地址哈希命名。
/// </summary>
/// <remarks>
/// 磁盘读写一律走 <see cref="ILocalStorage"/>；失败地址本会话不再重试。
/// </remarks>
public sealed class CoverImageService : ICoverImageService, IDisposable
{
    private const int MaxEntries = 256;
    private const int DecodeWidth = 256;
    private const string CoverDirectory = "covers";
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(10);

    private readonly ILogger<CoverImageService> _logger;
    private readonly ILocalStorage _storage;
    private readonly HttpClient _http;
    private readonly Dictionary<string, Bitmap> _memory = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _order = new();
    private readonly ConcurrentDictionary<string, byte> _failed = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<Task<Bitmap?>>> _inflight = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    /// <summary>由容器创建。</summary>
    public CoverImageService(ILogger<CoverImageService> logger, ILocalStorage storage)
        : this(logger, storage, CreateDefaultHandler())
    {
    }

    /// <summary>完整构造：显式注入 HTTP 传输，供测试替换。</summary>
    internal CoverImageService(ILogger<CoverImageService> logger, ILocalStorage storage, HttpMessageHandler handler)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        ArgumentNullException.ThrowIfNull(handler);
        _http = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>当前常驻内存的封面数量（测试用）。</summary>
    internal int MemoryCount
    {
        get
        {
            lock (_gate)
            {
                return _memory.Count;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _http.Dispose();

        lock (_gate)
        {
            foreach (var bitmap in _memory.Values)
            {
                bitmap.Dispose();
            }

            _memory.Clear();
            _order.Clear();
        }
    }

    /// <inheritdoc />
    public async Task<Bitmap?> GetAsync(Uri? uri, CancellationToken cancellationToken = default)
    {
        if (uri is null)
        {
            return null;
        }

        var key = uri.ToString();

        var cached = TryGetMemory(key);
        if (cached is not null)
        {
            return cached;
        }

        if (_failed.ContainsKey(key))
        {
            return null;
        }

        // 同一地址并发请求共享同一次加载：列表一次追加几十行时不会重复下载同一张封面。
        var lazy = _inflight.GetOrAdd(
            key,
            _ => new Lazy<Task<Bitmap?>>(() => LoadAsync(key, uri, cancellationToken)));
        try
        {
            return await lazy.Value.ConfigureAwait(false);
        }
        finally
        {
            if (lazy.IsValueCreated && lazy.Value.IsCompleted)
            {
                _inflight.TryRemove(key, out _);
            }
        }
    }

    private async Task<Bitmap?> LoadAsync(string key, Uri uri, CancellationToken cancellationToken)
    {
        var bytes = await _storage.ReadBytesAsync(DiskPath(key), cancellationToken).ConfigureAwait(false);
        if (bytes is null)
        {
            bytes = await DownloadAsync(uri, cancellationToken).ConfigureAwait(false);
            if (bytes is not null)
            {
                await TryWriteDiskAsync(key, bytes, cancellationToken).ConfigureAwait(false);
            }
        }

        if (bytes is null)
        {
            _failed.TryAdd(key, 0);
            return null;
        }

        var bitmap = Decode(bytes);
        if (bitmap is null)
        {
            _failed.TryAdd(key, 0);
            return null;
        }

        AddToMemory(key, bitmap);
        return bitmap;
    }

    private Bitmap? TryGetMemory(string key)
    {
        lock (_gate)
        {
            if (!_memory.TryGetValue(key, out var bitmap))
            {
                return null;
            }

            // 命中即移到队尾，保持 LRU 顺序。
            _order.Remove(key);
            _order.AddLast(key);
            return bitmap;
        }
    }

    private void AddToMemory(string key, Bitmap bitmap)
    {
        lock (_gate)
        {
            if (_memory.ContainsKey(key))
            {
                _order.Remove(key);
            }

            _memory[key] = bitmap;
            _order.AddLast(key);

            // 逐出只丢引用、不 Dispose：行视图仍可能正拿这张位图渲染，释放会抛 ObjectDisposedException。
            while (_order.Count > MaxEntries)
            {
                var oldest = _order.First!.Value;
                _order.RemoveFirst();
                _memory.Remove(oldest);
            }
        }
    }

    private async Task<byte[]?> DownloadAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("Referer", BiliWebConstants.Referer);
            request.Headers.TryAddWithoutValidation("User-Agent", BiliWebConstants.UserAgent);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(DownloadTimeout);

            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("封面下载失败：HTTP {Status}，{Uri}", (int)response.StatusCode, uri);
                return null;
            }

            return await response.Content.ReadAsByteArrayAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("封面下载超时：{Uri}", uri);
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            _logger.LogDebug(ex, "封面下载失败：{Uri}", uri);
            return null;
        }
    }

    private Bitmap? Decode(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            return Bitmap.DecodeToWidth(stream, DecodeWidth);
        }
        catch (Exception ex)
        {
            // 封面只是展示要素：任何解码失败都不该把调用方拖垮。
            _logger.LogDebug(ex, "封面解码失败");
            return null;
        }
    }

    private async Task TryWriteDiskAsync(string key, byte[] bytes, CancellationToken cancellationToken)
    {
        try
        {
            await _storage.WriteBytesAsync(DiskPath(key), bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "封面写盘失败");
        }
    }

    private static string DiskPath(string key) => CoverDirectory + "/" + Hash(key);

    private static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static HttpMessageHandler CreateDefaultHandler()
        => new HttpClientHandler
        {
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip
                | System.Net.DecompressionMethods.Deflate
                | System.Net.DecompressionMethods.Brotli,
        };
}
