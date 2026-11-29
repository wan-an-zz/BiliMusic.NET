using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Errors;
using BiliMusicDotNet.Models.Exceptions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 错误分类与文案：映射表 8 行逐条断言。
/// </summary>
public sealed class BiliErrorMessagesTests
{
    [Fact]
    public void None是第一个成员值为0()
    {
        Assert.Equal(0, (int)BiliErrorKind.None);
    }

    [Fact]
    public void 负412归为风控()
    {
        var ex = new BiliApiException(-412, "请求被拦截", "/x/test");

        Assert.Equal(BiliErrorKind.RiskControl, BiliErrorMessages.Classify(ex));
        Assert.Equal("请求太频繁，稍后再试", BiliErrorMessages.Describe(ex));
    }

    [Fact]
    public void 负352归为风控且文案不含重新登录()
    {
        var ex = new BiliApiException(-352, "校验失败", "/x/test");

        Assert.Equal(BiliErrorKind.RiskControl, BiliErrorMessages.Classify(ex));
        Assert.Equal("B 站校验未通过，稍后再试", BiliErrorMessages.Describe(ex));
        Assert.DoesNotContain("重新登录", BiliErrorMessages.Describe(ex));
    }

    [Fact]
    public void 负799归为风控()
    {
        var ex = new BiliApiException(-799, "限流", "/x/test");

        Assert.Equal(BiliErrorKind.RiskControl, BiliErrorMessages.Classify(ex));
        Assert.Equal("请求被限流，稍后再试", BiliErrorMessages.Describe(ex));
    }

    [Theory]
    [InlineData(-101)]
    [InlineData(-403)]
    public void 登录失效归为Auth(int code)
    {
        var ex = new BiliApiException(code, "未登录", "/x/test");

        Assert.Equal(BiliErrorKind.Auth, BiliErrorMessages.Classify(ex));
        Assert.Equal("登录已失效，请重新登录", BiliErrorMessages.Describe(ex));
    }

    [Fact]
    public void 其它业务码归为Server()
    {
        var ex = new BiliApiException(-1, "未知错误", "/x/test");

        Assert.Equal(BiliErrorKind.Server, BiliErrorMessages.Classify(ex));
        Assert.Equal("B 站忙，稍后再试", BiliErrorMessages.Describe(ex));
    }

    [Fact]
    public void 网络异常归为Network()
    {
        var http = new HttpRequestException("连接失败");
        var io = new IOException("读写失败");
        var socket = new SocketException();

        Assert.Equal(BiliErrorKind.Network, BiliErrorMessages.Classify(http));
        Assert.Equal(BiliErrorKind.Network, BiliErrorMessages.Classify(io));
        Assert.Equal(BiliErrorKind.Network, BiliErrorMessages.Classify(socket));
        Assert.Equal("网络不稳定，检查网络后重试", BiliErrorMessages.Describe(http));
    }

    [Fact]
    public void 超时归为Network()
    {
        var ex = new TaskCanceledException();

        Assert.Equal(BiliErrorKind.Network, BiliErrorMessages.Classify(ex));
        Assert.Equal("请求超时，稍后再试", BiliErrorMessages.Describe(ex));
    }

    [Fact]
    public void 其余归为Unknown()
    {
        var ex = new InvalidOperationException("未知");

        Assert.Equal(BiliErrorKind.Unknown, BiliErrorMessages.Classify(ex));
        Assert.Equal("出了点问题，稍后再试", BiliErrorMessages.Describe(ex));
    }
}
