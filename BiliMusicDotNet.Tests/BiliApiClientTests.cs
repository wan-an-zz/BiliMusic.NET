using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Exceptions;
using BiliMusicDotNet.Models.Login;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// B 站请求客户端：Cookie/UA、buvid3、重试、错误码、Clone 语义与节流。
/// </summary>
public sealed class BiliApiClientTests
{
    private const string SpiBody = """{"code":0,"message":"0","ttl":1,"data":{"b_3":"DEMOBUVID3"}}""";
    private const string NavBody = """{"code":-101,"message":"未登录","ttl":1,"data":{"wbi_img":{"img_url":"https://i0.hdslb.com/bfs/wbi/7cd084941338484aae1ad9425b84077c.png","sub_url":"https://i0.hdslb.com/bfs/wbi/4932caff0ff746eab6f01bf08b70ac45.png"}}}""";
    private const string SuccessBody = """{"code":0,"message":"0","ttl":1,"data":{"ok":true}}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task 携带CookieUA与默认Referer()
    {
        var credentials = new BiliLoginCredentials("sess", "jct", "123", "SESSDATA=abc; bili_jct=jct; buvid3=existing");
        var store = new FakeCredentialStore();
        await store.SaveAsync(credentials, Ct);
        var handler = new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json(SuccessBody));
        using var client = CreateClient(handler, store);

        await client.GetAsync("/x/web-interface/view", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);

        var request = handler.Requests.First(r => r.Uri.AbsolutePath.Contains("view"));
        Assert.Contains("SESSDATA=abc", request.Cookie);
        Assert.StartsWith("https://www.bilibili.com", request.Referer);
        Assert.StartsWith("Mozilla/5.0", request.UserAgent);
    }

    [Fact]
    public async Task 未登录请求需要登录时抛101()
    {
        using var client = CreateClient(new FakeBiliHandler(_ => Responses.Json(SuccessBody)));

        var ex = await Assert.ThrowsAsync<BiliApiException>(() =>
            client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(RequireLogin: true, SkipThrottle: true), Ct));

        Assert.Equal(-101, ex.Code);
    }

    [Fact]
    public async Task buvid3只取一次()
    {
        var handler = new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json(SuccessBody));
        using var client = CreateClient(handler);

        await client.GetAsync("/x/a", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);
        await client.GetAsync("/x/b", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);

        var spiCount = handler.Requests.Count(r => r.Uri.AbsolutePath.Contains("finger/spi"));
        Assert.Equal(1, spiCount);
        var first = handler.Requests.First(r => r.Uri.AbsolutePath.Contains("/x/a"));
        Assert.Contains("buvid3=DEMOBUVID3", first.Cookie);
    }

    [Fact]
    public async Task 负412退避后重试一次()
    {
        var mainCalls = 0;
        var handler = new FakeBiliHandler(url =>
        {
            if (url.Contains("/x/frontend/finger/spi")) return Responses.Json(SpiBody);
            mainCalls++;
            return mainCalls == 1
                ? Responses.Json("""{"code":-412,"message":"请求被拦截","ttl":1,"data":null}""")
                : Responses.Json(SuccessBody);
        });
        using var client = CreateClient(handler);

        var data = await client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);

        Assert.Equal(2, mainCalls);
        Assert.True(data.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task 负352重取密钥并退避两次()
    {
        var mainCalls = 0;
        var handler = new FakeBiliHandler(url =>
        {
            if (url.Contains("/x/frontend/finger/spi")) return Responses.Json(SpiBody);
            if (url.Contains("/x/web-interface/nav")) return Responses.Json(NavBody);
            mainCalls++;
            return Responses.Json("""{"code":-352,"message":"校验失败","ttl":1,"data":null}""");
        });
        using var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<BiliApiException>(() =>
            client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(UseWbi: true, SkipThrottle: true), Ct));

        Assert.Equal(-352, ex.Code);
        Assert.Equal(3, mainCalls);
    }

    [Fact]
    public async Task 负799不重试()
    {
        var mainCalls = 0;
        var handler = new FakeBiliHandler(url =>
        {
            if (url.Contains("/x/frontend/finger/spi")) return Responses.Json(SpiBody);
            mainCalls++;
            return Responses.Json("""{"code":-799,"message":"限流","ttl":1,"data":null}""");
        });
        using var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<BiliApiException>(() =>
            client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct));

        Assert.Equal(-799, ex.Code);
        Assert.Equal(1, mainCalls);
    }

    [Fact]
    public async Task 非0业务码抛出BiliApiException()
    {
        using var client = CreateClient(new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json("""{"code":-1,"message":"出错","ttl":1,"data":null}""")));

        var ex = await Assert.ThrowsAsync<BiliApiException>(() =>
            client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct));

        Assert.Equal(-1, ex.Code);
    }

    [Fact]
    public async Task data缺失返回Null()
    {
        using var client = CreateClient(new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json("""{"code":0,"message":"0","ttl":1}""")));

        var data = await client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);

        Assert.Equal(JsonValueKind.Null, data.ValueKind);
    }

    [Fact]
    public async Task HTTP503映射为负503()
    {
        var handler = new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("busy") });
        using var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<BiliApiException>(() =>
            client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct));

        Assert.Equal(-503, ex.Code);
    }

    [Fact]
    public async Task 响应非JSON映射为负1000()
    {
        using var client = CreateClient(new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not-json") }));

        var ex = await Assert.ThrowsAsync<BiliApiException>(() =>
            client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct));

        Assert.Equal(-1000, ex.Code);
    }

    [Fact]
    public async Task 返回的JsonElement在文档释放后仍可用()
    {
        using var client = CreateClient(new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json(SuccessBody)));

        var data = await client.GetAsync("/x/test", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);

        GC.Collect();
        GC.WaitForPendingFinalizers();

        Assert.True(data.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task 节流使两次请求间隔不小于300毫秒()
    {
        var handler = new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json(SuccessBody));
        using var client = CreateClient(handler);

        var stopwatch = Stopwatch.StartNew();
        await client.GetAsync("/x/a", Empty, cancellationToken: Ct);
        await client.GetAsync("/x/b", Empty, cancellationToken: Ct);
        stopwatch.Stop();

        Assert.True(stopwatch.ElapsedMilliseconds >= 250, $"实际耗时 {stopwatch.ElapsedMilliseconds}ms");
    }

    [Fact]
    public async Task SkipThrottle时不等待()
    {
        var handler = new FakeBiliHandler(url => url.Contains("/x/frontend/finger/spi")
            ? Responses.Json(SpiBody)
            : Responses.Json(SuccessBody));
        using var client = CreateClient(handler);

        var stopwatch = Stopwatch.StartNew();
        await client.GetAsync("/x/a", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);
        await client.GetAsync("/x/b", Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct);
        stopwatch.Stop();

        Assert.True(stopwatch.ElapsedMilliseconds < 250, $"实际耗时 {stopwatch.ElapsedMilliseconds}ms");
    }

    [Fact]
    public async Task 同域请求同一时刻只发一个()
    {
        var active = 0;
        var max = 0;
        var gate = new object();
        var handler = new FakeBiliHandler(url =>
        {
            if (url.Contains("/x/frontend/finger/spi"))
            {
                return Responses.Json(SpiBody);
            }

            lock (gate)
            {
                active++;
                max = Math.Max(max, active);
            }

            Thread.Sleep(120);

            lock (gate)
            {
                active--;
            }

            return Responses.Json(SuccessBody);
        });
        using var client = CreateClient(handler);

        var tasks = new[] { "/x/a", "/x/b", "/x/c" }
            .Select(path => Task.Run(() =>
                client.GetAsync(path, Empty, new BiliApiRequestOptions(SkipThrottle: true), Ct)))
            .ToArray();
        await Task.WhenAll(tasks);

        Assert.Equal(1, max);
    }

    private static IReadOnlyDictionary<string, string?> Empty => new Dictionary<string, string?>();

    private static BiliApiClient CreateClient(FakeBiliHandler handler, FakeCredentialStore? store = null)
        => new(handler, store ?? new FakeCredentialStore(), new WbiSigner(), NullLogger<BiliApiClient>.Instance, TimeProvider.System);
}
