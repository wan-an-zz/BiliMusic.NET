using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace BiliMusicDotNet.Services;

/// <summary>
/// 用 HTTP Range 请求模拟可定位文件，供 BASS 的 FileProcedures 读取。
/// </summary>
/// <remarks>
/// BASS 的 URL 流无法解析 DASH 分片 m4s；文件回调可以 Seek，因此改用本类按块拉取。
/// 读取在 BASS 解码线程上同步执行，块缓存把随机定位的请求次数压到可接受范围。
/// </remarks>
internal sealed class HttpFileSource : IDisposable
{
    private const int BlockSize = 512 * 1024;
    private const long MaxCachedBytes = 12L * 1024 * 1024;
    private const string Referer = "https://www.bilibili.com";

    private readonly HttpClient _http;
    private readonly string _url;
    private readonly object _gate = new();
    private readonly Dictionary<long, byte[]> _blocks = new();
    private readonly Queue<long> _lru = new();

    private long _cachedBytes;
    private long _length;
    private long _position;
    private byte[]? _wholeFile;
    private Exception? _lastError;
    private bool _disposed;

    public HttpFileSource(string url, HttpClient http)
    {
        _url = url;
        _http = http;
    }

    /// <summary>文件总字节数。</summary>
    public long Length
    {
        get
        {
            lock (_gate)
            {
                return _length;
            }
        }
    }

    /// <summary>最近一次回调中发生的异常，供建流失败时展示。</summary>
    public Exception? LastError
    {
        get
        {
            lock (_gate)
            {
                return _lastError;
            }
        }
    }

    /// <summary>获取文件长度；不支持 HEAD 时退化为 Range 0-0。</summary>
    public void EnsureLength()
    {
        lock (_gate)
        {
            if (_length > 0)
            {
                return;
            }

            EnsureLengthCore();
        }
    }

    /// <summary>从当前位置读取数据。</summary>
    /// <param name="buffer">BASS 提供的目标缓冲区。</param>
    /// <param name="length">最多读取的字节数。</param>
    /// <returns>实际读取字节数；文件结束时返回 -1。</returns>
    public int Read(IntPtr buffer, int length)
    {
        lock (_gate)
        {
            try
            {
                if (_disposed || length <= 0)
                {
                    return _disposed ? -1 : 0;
                }

                if (_length <= 0 || _position >= _length)
                {
                    return -1;
                }

                var total = 0;
                while (total < length && _position < _length)
                {
                    if (_wholeFile is not null)
                    {
                        var available = (int)Math.Min(length - total, _wholeFile.Length - _position);
                        if (available <= 0)
                        {
                            break;
                        }

                        Marshal.Copy(_wholeFile, (int)_position, IntPtr.Add(buffer, total), available);
                        _position += available;
                        total += available;
                        continue;
                    }

                    var blockIndex = _position / BlockSize;
                    var blockStart = blockIndex * BlockSize;
                    var block = GetBlock(blockIndex);
                    if (block.Length == 0)
                    {
                        break;
                    }

                    var offset = (int)(_position - blockStart);
                    if (offset >= block.Length)
                    {
                        break;
                    }

                    var take = Math.Min(block.Length - offset, length - total);
                    Marshal.Copy(block, offset, IntPtr.Add(buffer, total), take);
                    _position += take;
                    total += take;
                }

                return total > 0 ? total : -1;
            }
            catch (Exception ex)
            {
                _lastError = ex;
                return -1;
            }
        }
    }

    /// <summary>把读取位置移动到绝对字节偏移。</summary>
    /// <param name="offset">从文件开头算起的偏移。</param>
    /// <returns>偏移合法时为 <see langword="true"/>。</returns>
    public bool Seek(long offset)
    {
        lock (_gate)
        {
            if (_disposed || offset < 0 || (_length > 0 && offset > _length))
            {
                return false;
            }

            _position = offset;
            return true;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _blocks.Clear();
            _wholeFile = null;
            _cachedBytes = 0;
        }
    }

    private void EnsureLengthCore()
    {
        try
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, _url);
            AddHeaders(head);
            using var response = _http
                .SendAsync(head, HttpCompletionOption.ResponseHeadersRead)
                .GetAwaiter()
                .GetResult();

            if (response.IsSuccessStatusCode
                && response.Content.Headers.ContentLength is long length
                && length > 0)
            {
                _length = length;
                return;
            }
        }
        catch (Exception ex)
        {
            _lastError = ex;
        }

        var probe = FetchRange(0, 0);
        if (probe.WholeFile)
        {
            _wholeFile = probe.Data;
            _length = probe.Data.Length;
            return;
        }

        if (probe.TotalLength is long total && total > 0)
        {
            _length = total;
        }

        if (_length <= 0)
        {
            throw new InvalidOperationException("无法确定音频文件长度。", _lastError);
        }
    }

    private byte[] GetBlock(long blockIndex)
    {
        if (_blocks.TryGetValue(blockIndex, out var cached))
        {
            return cached;
        }

        var start = blockIndex * BlockSize;
        var end = Math.Min(start + BlockSize, _length) - 1;
        if (end < start)
        {
            return [];
        }

        var result = FetchRange(start, end);
        if (result.WholeFile)
        {
            _wholeFile = result.Data;
            _length = result.Data.Length;
            var count = (int)Math.Min(BlockSize, _wholeFile.Length - start);
            var slice = new byte[Math.Max(0, count)];
            Array.Copy(_wholeFile, start, slice, 0L, slice.Length);
            return slice;
        }

        if (result.TotalLength is long total && total > 0)
        {
            _length = total;
        }

        var block = result.Data;
        _blocks[blockIndex] = block;
        _lru.Enqueue(blockIndex);
        _cachedBytes += block.Length;

        while (_cachedBytes > MaxCachedBytes && _lru.Count > 0)
        {
            var evicted = _lru.Dequeue();
            if (_blocks.Remove(evicted, out var old))
            {
                _cachedBytes -= old.Length;
            }
        }

        return block;
    }

    private RangeResult FetchRange(long start, long end)
    {
        try
        {
            return FetchRangeOnce(start, end);
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            _lastError = ex;
            return FetchRangeOnce(start, end);
        }
    }

    private RangeResult FetchRangeOnce(long start, long end)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _url);
        request.Headers.Range = new RangeHeaderValue(start, end);
        AddHeaders(request);

        using var response = _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead)
            .GetAwaiter()
            .GetResult();

        if (response.StatusCode == HttpStatusCode.PartialContent)
        {
            var data = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            if (data.Length == 0)
            {
                throw new InvalidOperationException("音频服务器返回了空的分片。");
            }

            return new RangeResult(data, false, response.Content.Headers.ContentRange?.Length);
        }

        if (response.StatusCode == HttpStatusCode.OK)
        {
            var data = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            return new RangeResult(data, true, data.Length);
        }

        throw new HttpRequestException($"音频请求失败：HTTP {(int)response.StatusCode}。");
    }

    private static bool IsTransient(Exception exception)
        => exception is HttpRequestException or IOException or TaskCanceledException;

    private static void AddHeaders(HttpRequestMessage request)
    {
        request.Headers.TryAddWithoutValidation("Referer", Referer);
        request.Headers.TryAddWithoutValidation("User-Agent", BassAudioEngine.UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "*/*");
    }

    private readonly record struct RangeResult(byte[] Data, bool WholeFile, long? TotalLength);
}
