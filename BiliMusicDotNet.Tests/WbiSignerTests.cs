using System.Collections.Generic;
using BiliMusicDotNet.Services;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// WBI 签名：固定输入固定输出、排序、编码与末尾 w_rid。
/// </summary>
public sealed class WbiSignerTests
{
    private const string ImgKey = "7cd084941338484aae1ad9425b84077c";
    private const string SubKey = "4932caff0ff746eab6f01bf08b70ac45";

    [Fact]
    public void 固定数据出固定签名()
    {
        var signer = new WbiSigner();

        var result = signer.BuildSignedQuery(
            new Dictionary<string, string?> { ["bvid"] = "BV1aJaz6yEgq", ["cid"] = "42435085521" },
            ImgKey,
            SubKey,
            1700000000);

        Assert.Equal(
            "bvid=BV1aJaz6yEgq&cid=42435085521&wts=1700000000&w_rid=96c67b7bff4c99293bb3dbc50f0f86fb",
            result);
    }

    [Fact]
    public void 键按Ordinal升序排序()
    {
        var signer = new WbiSigner();

        var result = signer.BuildSignedQuery(
            new Dictionary<string, string?> { ["b"] = "2", ["a"] = "1", ["c"] = "3" },
            ImgKey,
            SubKey,
            1000);

        Assert.StartsWith("a=1&b=2&c=3&wts=1000&w_rid=", result);
    }

    [Fact]
    public void 空格编码成百分号20()
    {
        var signer = new WbiSigner();

        var result = signer.BuildSignedQuery(
            new Dictionary<string, string?> { ["q"] = "hello world" },
            ImgKey,
            SubKey,
            1000);

        Assert.StartsWith("q=hello%20world&wts=1000&w_rid=", result);
        Assert.DoesNotContain("+", result);
    }

    [Fact]
    public void 剥掉特殊字符再编码()
    {
        var signer = new WbiSigner();

        var result = signer.BuildSignedQuery(
            new Dictionary<string, string?> { ["q"] = "a!b'c(d)e*f" },
            ImgKey,
            SubKey,
            1000);

        Assert.StartsWith("q=abcdef&wts=1000&w_rid=", result);
    }

    [Fact]
    public void w_rid在末尾且为32位小写十六进制()
    {
        var signer = new WbiSigner();

        var result = signer.BuildSignedQuery(
            new Dictionary<string, string?> { ["q"] = "x" },
            ImgKey,
            SubKey,
            1000);

        Assert.Matches("&w_rid=[0-9a-f]{32}$", result);
    }

    [Fact]
    public void wts参与签名()
    {
        var signer = new WbiSigner();
        var parameters = new Dictionary<string, string?> { ["q"] = "x" };

        var first = signer.BuildSignedQuery(parameters, ImgKey, SubKey, 1000);
        var second = signer.BuildSignedQuery(parameters, ImgKey, SubKey, 2000);

        Assert.Contains("wts=1000", first);
        Assert.Contains("wts=2000", second);
        Assert.NotEqual(first, second);
    }
}
