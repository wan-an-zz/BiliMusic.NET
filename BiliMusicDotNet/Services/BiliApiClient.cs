using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Bili;
using BiliMusicDotNet.Models.Exceptions;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="IBiliApiClient"/> 的默认实现：统一域名、UA、Cookie、WBI 签名、节流与重试。
/// </summary>
public sealed class BiliApiClient : IBiliApiClient, IDisposable
{
    private const string SpiPath = "/x/frontend/finger/spi";
    private const string NavPath = "/x/web-interface/nav";

    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan WbiKeyTtl = TimeSpan.FromHours(6);
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20);
    private static readonly SemaphoreSlim DomainGate = new(1, 1);
    private static DateTimeOffset _lastRequestAt = DateTimeOffset.MinValue;

    private readonly ICredentialService _credential;
    private readonly IWbiSigner _signer;
    private readonly ILogger<BiliApiClient> _logger;
    private readonly TimeProvider _time;
    private readonly HttpClient _http;

    private string? _buvid3;
    private string? _imgKey;
    private string? _subKey;
    private DateTimeOffset _wbiKeyFetchedAt = DateTimeOffset.MinValue;

    /// <summary>由容器创建。</summary>
    public BiliApiClient(
        ICredentialService credentialService,
        IWbiSigner signer,
        ILogger<BiliApiClient> logger,
        TimeProvider timeProvider)
        : this(CreateDefaultHandler(), credentialService, signer, logger, timeProvider)
    {
    }

    /// <summary>完整构造：显式注入 HTTP 传输，供测试替换。</summary>
    internal BiliApiClient(
        HttpMessageHandler handler,
        ICredentialService credentialService,
        IWbiSigner signer,
        ILogger<BiliApiClient> logger,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _credential = credentialService ?? throw new ArgumentNullException(nameof(credentialService));
        _signer = signer ?? throw new ArgumentNullException(nameof(signer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _http = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private static HttpMessageHandler CreateDefaultHandler()
        => new HttpClientHandler
        {
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip
                | System.Net.DecompressionMethods.Deflate
                | System.Net.DecompressionMethods.Brotli,
        };

    /// <inheritdoc />
    public async Task<JsonElement> GetAsync(
        string path,
        IReadOnlyDictionary<string, string?> query,
        BiliApiRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(query);
        var opts = options ?? new BiliApiRequestOptions();

        var cookie = _credential.Current?.CookieHeader;
        if (opts.RequireLogin && string.IsNullOrWhiteSpace(cookie))
        {
            throw new BiliApiException(-101, "账号未登录", path);
        }

        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                return await SendOnceAsync(path, query, opts, cookie, cancellationToken).ConfigureAwait(false);
            }
            catch (BiliApiException ex) when (ex.Code == -412 && attempt == 1)
            {
                _logger.LogWarning("请求被风控（-412），500 毫秒后重试：{Path}", path);
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
            }
            catch (BiliApiException ex) when (ex.Code == -352 && attempt <= 2)
            {
                ClearWbiKeys();
                var backoff = TimeSpan.FromSeconds(attempt == 1 ? 1 : 2);
                _logger.LogWarning("签名校验失败（-352），{Seconds} 秒后重试：{Path}", backoff.TotalSeconds, path);
                await Task.Delay(backoff, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<JsonElement> SendOnceAsync(
        string path,
        IReadOnlyDictionary<string, string?> query,
        BiliApiRequestOptions opts,
        string? cookie,
        CancellationToken cancellationToken)
    {
        await ThrottleAsync(opts.SkipThrottle, cancellationToken).ConfigureAwait(false);

        var cookieHeader = await BuildCookieHeaderAsync(cookie, cancellationToken).ConfigureAwait(false);

        string queryString;
        if (opts.UseWbi)
        {
            await EnsureWbiKeysAsync(cookie, cancellationToken).ConfigureAwait(false);
            queryString = _signer.BuildSignedQuery(query, _imgKey!, _subKey!, _time.GetUtcNow().ToUnixTimeSeconds());
        }
        else
        {
            queryString = BuildPlainQuery(query);
        }

        var url = BiliWebConstants.ApiOrigin + path + (queryString.Length == 0 ? string.Empty : "?" + queryString);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("Referer", opts.Referer ?? BiliWebConstants.Referer);
        request.Headers.TryAddWithoutValidation("Origin", BiliWebConstants.Referer);
        request.Headers.TryAddWithoutValidation("User-Agent", BiliWebConstants.UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        if (!string.IsNullOrWhiteSpace(cookieHeader))
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        }

        var timeout = opts.Timeout ?? DefaultTimeout;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        var stopwatch = Stopwatch.StartNew();
        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
            .ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
        stopwatch.Stop();

        _logger.LogDebug(
            "B 站请求完成：{Path}，HTTP {Status}，耗时 {Elapsed}ms",
            path,
            (int)response.StatusCode,
            stopwatch.ElapsedMilliseconds);

        if (!response.IsSuccessStatusCode)
        {
            throw new BiliApiException(
                -(int)response.StatusCode,
                response.ReasonPhrase ?? "HTTP 请求失败",
                path);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new BiliApiException(-1000, "响应不是合法 JSON", path);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new BiliApiException(-1000, "响应不是合法 JSON", path);
            }

            var code = GetInt32(root, "code");
            if (code != 0)
            {
                throw new BiliApiException(code, GetString(root, "message") ?? "未知错误", path);
            }

            if (!root.TryGetProperty("data", out var data) || data.ValueKind == JsonValueKind.Null)
            {
                return JsonSerializer.SerializeToElement<object?>(null);
            }

            return data.Clone();
        }
    }

    private async Task ThrottleAsync(bool skip, CancellationToken cancellationToken)
    {
        if (skip)
        {
            return;
        }

        await DomainGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = _time.GetUtcNow();
            var remaining = MinRequestInterval - (now - _lastRequestAt);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, cancellationToken).ConfigureAwait(false);
            }

            _lastRequestAt = _time.GetUtcNow();
        }
        finally
        {
            DomainGate.Release();
        }
    }

    private async Task<string> BuildCookieHeaderAsync(string? cookie, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(cookie) && cookie.Contains("buvid3", StringComparison.Ordinal))
        {
            return cookie;
        }

        _buvid3 ??= await FetchBuvid3Async(cancellationToken).ConfigureAwait(false);
        if (_buvid3 is null)
        {
            return cookie ?? string.Empty;
        }

        return string.IsNullOrWhiteSpace(cookie)
            ? "buvid3=" + _buvid3
            : cookie + "; buvid3=" + _buvid3;
    }

    private async Task<string?> FetchBuvid3Async(CancellationToken cancellationToken)
    {
        var root = await SendRawAsync(SpiPath, null, cancellationToken).ConfigureAwait(false);
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return GetString(data, "b_3");
    }

    private async Task EnsureWbiKeysAsync(string? cookie, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        if (_imgKey is not null && _subKey is not null && now - _wbiKeyFetchedAt < WbiKeyTtl)
        {
            return;
        }

        // nav 未登录会返回 -101，但响应体里 data.wbi_img 仍然有效，所以直接读 body。
        var root = await SendRawAsync(NavPath, cookie, cancellationToken).ConfigureAwait(false);
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("wbi_img", out var wbiImg) || wbiImg.ValueKind != JsonValueKind.Object)
        {
            throw new BiliApiException(-1, "nav 响应缺少 wbi_img", NavPath);
        }

        var imgKey = ExtractWbiKey(GetString(wbiImg, "img_url"));
        var subKey = ExtractWbiKey(GetString(wbiImg, "sub_url"));
        if (imgKey is null || subKey is null)
        {
            throw new BiliApiException(-1, "nav 响应缺少 wbi_img", NavPath);
        }

        _imgKey = imgKey;
        _subKey = subKey;
        _wbiKeyFetchedAt = _time.GetUtcNow();
    }

    private async Task<JsonElement> SendRawAsync(string path, string? cookie, CancellationToken cancellationToken)
    {
        var url = BiliWebConstants.ApiOrigin + path;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("Referer", BiliWebConstants.Referer);
        request.Headers.TryAddWithoutValidation("User-Agent", BiliWebConstants.UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        if (!string.IsNullOrWhiteSpace(cookie))
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new BiliApiException(
                -(int)response.StatusCode,
                response.ReasonPhrase ?? "HTTP 请求失败",
                path);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new BiliApiException(-1000, "响应不是合法 JSON", path);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new BiliApiException(-1000, "响应不是合法 JSON", path);
            }

            return document.RootElement.Clone();
        }
    }

    /// <inheritdoc />
    public void Dispose() => _http.Dispose();

    private void ClearWbiKeys()
    {
        _imgKey = null;
        _subKey = null;
        _wbiKeyFetchedAt = DateTimeOffset.MinValue;
    }

    private static string BuildPlainQuery(IReadOnlyDictionary<string, string?> query)
        => string.Join(
            "&",
            query
                .Where(pair => pair.Value is not null)
                .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value!)));

    private static string? ExtractWbiKey(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var fileName = url.Split('/')[^1];
        var dot = fileName.LastIndexOf('.');
        return dot >= 0 ? fileName[..dot] : fileName;
    }

    private static string? GetString(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(name, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int GetInt32(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(name, out var value)
           && value.TryGetInt32(out var result)
            ? result
            : 0;
}
