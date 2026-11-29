using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using BiliMusicDotNet.Models.Errors;
using BiliMusicDotNet.Models.Exceptions;

namespace BiliMusicDotNet.Abstracts;

/// <summary>把 B 站请求异常归到统一分类，并给出可直接展示的文案。</summary>
public static class BiliErrorMessages
{
    /// <summary>归类异常；永不返回 <see cref="BiliErrorKind.None"/>。</summary>
    /// <param name="exception">请求抛出的异常。</param>
    public static BiliErrorKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is BiliApiException api)
        {
            return api.Code switch
            {
                -412 or -352 or -799 => BiliErrorKind.RiskControl,
                -101 or -403 => BiliErrorKind.Auth,
                _ => BiliErrorKind.Server,
            };
        }

        if (exception is HttpRequestException or IOException or SocketException)
        {
            return BiliErrorKind.Network;
        }

        if (exception is TaskCanceledException)
        {
            return BiliErrorKind.Network;
        }

        return BiliErrorKind.Unknown;
    }

    /// <summary>给出可直接展示的错误文案。</summary>
    /// <param name="exception">请求抛出的异常。</param>
    public static string Describe(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is BiliApiException api)
        {
            return api.Code switch
            {
                -412 => "请求太频繁，稍后再试",
                -352 => "B 站校验未通过，稍后再试",
                -799 => "请求被限流，稍后再试",
                -101 or -403 => "登录已失效，请重新登录",
                _ => "B 站忙，稍后再试",
            };
        }

        if (exception is TaskCanceledException)
        {
            return "请求超时，稍后再试";
        }

        if (exception is HttpRequestException or IOException or SocketException)
        {
            return "网络不稳定，检查网络后重试";
        }

        return "出了点问题，稍后再试";
    }
}
