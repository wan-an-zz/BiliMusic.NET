using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using BiliMusicDotNet.Services;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 文件回调的 HTTP Range 源：长度探测、分块读取、Seek、EOF 与整文件回退。
/// </summary>
public sealed class MusicFileSourceTests
{
    [Fact]
    public void 长度_优先使用HEAD()
    {
        var data = CreateData(1024);
        var handler = new RangeHandler(data);
        using var http = new HttpClient(handler);
        var source = new HttpFileSource("https://cdn.example/a.m4s", http);

        source.EnsureLength();

        Assert.Equal(data.Length, source.Length);
        Assert.Equal(1, handler.HeadCount);
        Assert.Equal(0, handler.GetCount);
    }

    [Fact]
    public void 顺序读取_同一块只请求一次()
    {
        var data = CreateData(600_000);
        var handler = new RangeHandler(data);
        using var http = new HttpClient(handler);
        var source = new HttpFileSource("https://cdn.example/a.m4s", http);
        source.EnsureLength();

        var first = Read(source, 1000);
        var second = Read(source, 1000);

        Assert.Equal(data[..1000], first);
        Assert.Equal(data[1000..2000], second);
        Assert.Equal(1, handler.GetCount);
        Assert.Equal("bytes=0-524287", handler.Ranges[0]);
    }

    [Fact]
    public void Seek_从绝对偏移继续读取()
    {
        var data = CreateData(1_200_000);
        var handler = new RangeHandler(data);
        using var http = new HttpClient(handler);
        var source = new HttpFileSource("https://cdn.example/a.m4s", http);
        source.EnsureLength();

        Assert.True(source.Seek(700_000));
        var actual = Read(source, 32);

        Assert.Equal(data[700_000..700_032], actual);
    }

    [Fact]
    public void 分块请求瞬时失败_重试一次()
    {
        var data = CreateData(1024);
        var handler = new RangeHandler(data) { FailFirstGet = true };
        using var http = new HttpClient(handler);
        using var source = new HttpFileSource("https://cdn.example/a.m4s", http);
        source.EnsureLength();

        var actual = Read(source, 64);

        Assert.Equal(data[..64], actual);
        Assert.Equal(2, handler.GetCount);
    }

    [Fact]
    public void HEAD失败时用Range0到0取长度()
    {
        var data = CreateData(4096);
        var handler = new RangeHandler(data) { HeadStatus = HttpStatusCode.MethodNotAllowed };
        using var http = new HttpClient(handler);
        var source = new HttpFileSource("https://cdn.example/a.m4s", http);

        source.EnsureLength();

        Assert.Equal(data.Length, source.Length);
        Assert.True(handler.HeadCount >= 1);
        Assert.Equal(1, handler.GetCount);
    }

    [Fact]
    public void 服务器忽略Range时_缓存整个文件()
    {
        var data = CreateData(4096);
        var handler = new RangeHandler(data) { IgnoreRange = true, HeadStatus = HttpStatusCode.MethodNotAllowed };
        using var http = new HttpClient(handler);
        var source = new HttpFileSource("https://cdn.example/a.m4s", http);
        source.EnsureLength();

        Assert.Equal(data.Length, source.Length);
        Assert.Equal(data[..64], Read(source, 64));
        Assert.True(source.Seek(2048));
        Assert.Equal(data[2048..2112], Read(source, 64));
    }

    [Fact]
    public void Dispose后读取返回EOF()
    {
        var data = CreateData(1024);
        var handler = new RangeHandler(data);
        using var http = new HttpClient(handler);
        var source = new HttpFileSource("https://cdn.example/a.m4s", http);
        source.EnsureLength();

        source.Dispose();

        var buffer = Marshal.AllocHGlobal(16);
        try
        {
            Assert.Equal(-1, source.Read(buffer, 16));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static byte[] Read(HttpFileSource source, int length)
    {
        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            var read = source.Read(buffer, length);
            Assert.True(read > 0);
            var result = new byte[read];
            Marshal.Copy(buffer, result, 0, read);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static byte[] CreateData(int length)
    {
        var data = new byte[length];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i % 251);
        }

        return data;
    }

    private sealed class RangeHandler(byte[] data) : HttpMessageHandler
    {
        private bool _failed;

        public HttpStatusCode HeadStatus { get; init; } = HttpStatusCode.OK;

        public bool IgnoreRange { get; init; }

        public bool FailFirstGet { get; init; }

        public int HeadCount { get; private set; }

        public int GetCount { get; private set; }

        public List<string> Ranges { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Head)
            {
                HeadCount++;
                if (HeadStatus != HttpStatusCode.OK)
                {
                    return Task.FromResult(new HttpResponseMessage(HeadStatus));
                }

                var head = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent([]),
                };
                head.Content.Headers.ContentLength = data.Length;
                return Task.FromResult(head);
            }

            GetCount++;
            if (FailFirstGet && !_failed)
            {
                _failed = true;
                throw new HttpRequestException("transient");
            }

            var range = request.Headers.Range?.Ranges.FirstOrDefault();
            if (IgnoreRange || range is null)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(data),
                });
            }

            var start = range.From ?? 0;
            var end = range.To ?? data.Length - 1;
            var chunk = data[(int)start..(int)(end + 1)];
            Ranges.Add($"bytes={start}-{end}");
            var content = new ByteArrayContent(chunk);
            content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, data.Length);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = content,
            });
        }
    }
}
