using System;
using System.Net;
using System.Net.Http;

namespace BiliMusicDotNet.Tools.MusicProbe;

/// <summary>探针共用的 HTTP 与 BASS 代理设置。</summary>
internal static class ProbeHttp
{
    /// <summary>创建带可选代理的传输。</summary>
    /// <param name="proxy">代理地址；为空时使用系统默认。</param>
    /// <returns>新的传输。</returns>
    public static HttpClientHandler CreateHandler(Uri? proxy)
    {
        var handler = new HttpClientHandler
        {
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.GZip
                | DecompressionMethods.Deflate
                | DecompressionMethods.Brotli,
        };

        if (proxy is not null)
        {
            handler.Proxy = new WebProxy(proxy);
            handler.UseProxy = true;
        }

        return handler;
    }

    /// <summary>把代理地址转成 BASS 接受的主机:端口形式。</summary>
    /// <param name="proxy">代理地址。</param>
    /// <returns>无代理时为空。</returns>
    public static string? FormatBassProxy(Uri? proxy)
    {
        if (proxy is null)
        {
            return null;
        }

        var userInfo = string.IsNullOrEmpty(proxy.UserInfo) ? string.Empty : proxy.UserInfo + "@";
        return userInfo + proxy.Host + ":" + proxy.Port;
    }
}
