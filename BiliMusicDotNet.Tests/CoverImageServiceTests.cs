using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 封面缓存：内存命中、磁盘命中、写盘经 <c>WriteBytesAsync</c>、失败不重试与 LRU 上限。
/// </summary>
public sealed class CoverImageServiceTests
{
    private static readonly Uri Cover = new("https://i0.hdslb.com/bfs/archive/a.jpg");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [AvaloniaFact]
    public async Task 首次下载后写盘且经WriteBytesAsync()
    {
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ => Responses.Bytes(TestImages.Png));
        using var service = NewService(storage, handler);

        var bitmap = await service.GetAsync(Cover, Ct);

        Assert.NotNull(bitmap);
        Assert.Equal(DiskPath(Cover), Assert.Single(storage.WriteBytesCalls));
        Assert.Single(handler.Requests);
    }

    [AvaloniaFact]
    public async Task 内存命中不再读盘或下载()
    {
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ => Responses.Bytes(TestImages.Png));
        using var service = NewService(storage, handler);

        var first = await service.GetAsync(Cover, Ct);
        var second = await service.GetAsync(Cover, Ct);

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Single(storage.ReadBytesCalls);
        Assert.Single(handler.Requests);
    }

    [AvaloniaFact]
    public async Task 磁盘命中不再下载()
    {
        var storage = new FakeLocalStorage();
        storage.Seed(DiskPath(Cover), TestImages.Png);
        var handler = new FakeBiliHandler(_ => Responses.Bytes(TestImages.Png));
        using var service = NewService(storage, handler);

        var bitmap = await service.GetAsync(Cover, Ct);

        Assert.NotNull(bitmap);
        Assert.Empty(handler.Requests);
        Assert.Empty(storage.WriteBytesCalls);
    }

    [AvaloniaFact]
    public async Task 下载失败返回null且不再重试()
    {
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var service = NewService(storage, handler);

        Assert.Null(await service.GetAsync(Cover, Ct));
        Assert.Null(await service.GetAsync(Cover, Ct));

        Assert.Single(handler.Requests);
        Assert.Empty(storage.WriteBytesCalls);
    }

    [AvaloniaFact]
    public async Task 空地址返回null()
    {
        var storage = new FakeLocalStorage();
        using var service = NewService(storage, new FakeBiliHandler(_ => Responses.Bytes(TestImages.Png)));

        Assert.Null(await service.GetAsync(null, Ct));
    }

    [AvaloniaFact]
    public async Task 解码失败返回null()
    {
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ => Responses.Bytes([1, 2, 3, 4]));
        using var service = NewService(storage, handler);

        Assert.Null(await service.GetAsync(Cover, Ct));
    }

    [AvaloniaFact]
    public async Task 内存缓存不超过256张()
    {
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ => Responses.Bytes(TestImages.Png));
        using var service = NewService(storage, handler);

        for (var index = 0; index < 257; index++)
        {
            await service.GetAsync(new Uri($"https://i0.hdslb.com/bfs/archive/{index}.jpg"), Ct);
        }

        Assert.Equal(256, service.MemoryCount);
    }

    [AvaloniaFact]
    public async Task 并发请求同一封面只下载一次()
    {
        using var gate = new ManualResetEventSlim(false);
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ =>
        {
            gate.Wait(TimeSpan.FromSeconds(5));
            return Responses.Bytes(TestImages.Png);
        });
        using var service = NewService(storage, handler);

        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(() => service.GetAsync(Cover, Ct))).ToArray();
        await Task.Delay(100);
        gate.Set();
        var bitmaps = await Task.WhenAll(tasks);

        Assert.Single(handler.Requests);
        Assert.All(bitmaps, bitmap => Assert.NotNull(bitmap));
    }

    [AvaloniaFact]
    public async Task 逐出后的位图不会被释放()
    {
        var storage = new FakeLocalStorage();
        var handler = new FakeBiliHandler(_ => Responses.Bytes(TestImages.Png));
        using var service = NewService(storage, handler);

        var first = await service.GetAsync(Cover, Ct);
        Assert.NotNull(first);

        for (var index = 0; index < 257; index++)
        {
            await service.GetAsync(new Uri($"https://i0.hdslb.com/bfs/archive/evict-{index}.jpg"), Ct);
        }

        // 逐出只是丢缓存引用：位图仍可能正被行视图渲染，访问它不能抛 ObjectDisposedException。
        Assert.True(first.PixelSize.Width > 0);
    }

    private static CoverImageService NewService(FakeLocalStorage storage, FakeBiliHandler handler)
        => new(NullLogger<CoverImageService>.Instance, storage, handler);

    private static string DiskPath(Uri uri)
        => "covers/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.ToString()))).ToLowerInvariant();
}
