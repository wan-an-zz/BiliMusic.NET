using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BiliMusicDotNet.Abstracts;

/// <summary>一次 B 站 GET 请求的可选项。</summary>
/// <param name="RequireLogin">为 <see langword="true"/> 时要求已登录，否则直接抛 <c>-101</c>。</param>
/// <param name="UseWbi">为 <see langword="true"/> 时对参数做 WBI 签名。</param>
/// <param name="Referer">覆盖默认 Referer。</param>
/// <param name="Timeout">覆盖默认超时。</param>
/// <param name="SkipThrottle">为 <see langword="true"/> 时跳过节流（仅测试与离线回放）。</param>
public sealed record BiliApiRequestOptions(
    bool RequireLogin = false,
    bool UseWbi = false,
    string? Referer = null,
    TimeSpan? Timeout = null,
    bool SkipThrottle = false);

/// <summary>B 站网页端请求客户端：统一域名、UA、Cookie、WBI 签名与节流。</summary>
public interface IBiliApiClient
{
    /// <summary>发起一次 GET 请求并返回 <c>data</c> 节点（缺失时返回 <c>Null</c>）。</summary>
    /// <param name="path">接口路径，形如 <c>/x/web-interface/view</c>。</param>
    /// <param name="query">业务查询参数。</param>
    /// <param name="options">请求选项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task<JsonElement> GetAsync(
        string path,
        IReadOnlyDictionary<string, string?> query,
        BiliApiRequestOptions? options = null,
        CancellationToken cancellationToken = default);
}
