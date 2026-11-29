using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>B 站音乐接口的固定响应与测试常量。</summary>
public static class MusicResponses
{
    /// <summary>默认测试 BV。</summary>
    public const string Bv1 = "BV1aJaz6yEgq";

    /// <summary>第二个测试 BV。</summary>
    public const string Bv2 = "BV1cupJ6EEff";

    /// <summary>第三个测试 BV。</summary>
    public const string Bv3 = "BV1xx411c7mD";

    /// <summary>第四个测试 BV。</summary>
    public const string Bv4 = "BV1yy411c7mE";

    /// <summary>默认 cid。</summary>
    public const long Cid = 42435085521;

    /// <summary>默认标题。</summary>
    public const string Title = "离去之原 中文ver.";

    /// <summary>默认 UP 主。</summary>
    public const string Owner = "hanser";

    /// <summary>默认时长（秒）。</summary>
    public const int DurationSeconds = 275;

    /// <summary>默认封面地址（协议相对，用于验证回填时升 https）。</summary>
    public const string CoverUrl = "//i0.hdslb.com/bfs/archive/demo.jpg";

    /// <summary>默认 UP 主 mid。</summary>
    public const long OwnerMid = 123456;

    /// <summary>最高音质地址。</summary>
    public const string HighUrl = "https://cdn.example/high.m4s";

    /// <summary>最高音质备用地址。</summary>
    public const string HighBackupUrl = "https://backup.example/high.m4s";

    /// <summary>低音质地址。</summary>
    public const string LowUrl = "https://cdn.example/low.m4s";

    /// <summary>构造 view 成功响应。</summary>
    /// <param name="bvid">BV 号。</param>
    /// <param name="cid">cid。</param>
    /// <param name="title">标题。</param>
    /// <param name="owner">UP 主。</param>
    /// <param name="duration">时长秒数。</param>
    /// <returns>HTTP 响应。</returns>
    public static HttpResponseMessage View(
        string bvid = Bv1,
        long cid = Cid,
        string title = Title,
        string owner = Owner,
        int duration = DurationSeconds)
        => Responses.Json(ViewBody(bvid, cid, title, owner, duration));

    /// <summary>构造 view 响应体。</summary>
    /// <param name="bvid">BV 号。</param>
    /// <param name="cid">cid。</param>
    /// <param name="title">标题。</param>
    /// <param name="owner">UP 主。</param>
    /// <param name="duration">时长秒数。</param>
    /// <returns>JSON 文本。</returns>
    public static string ViewBody(
        string bvid = Bv1,
        long cid = Cid,
        string title = Title,
        string owner = Owner,
        int duration = DurationSeconds)
        => JsonSerializer.Serialize(new
        {
            code = 0,
            message = "0",
            ttl = 1,
            data = new
            {
                bvid,
                cid,
                title,
                pic = CoverUrl,
                owner = new { mid = OwnerMid, name = owner },
                duration,
            },
        });

    /// <summary>构造 playurl 成功响应。</summary>
    /// <returns>HTTP 响应。</returns>
    public static HttpResponseMessage PlayUrl() => Responses.Json(PlayUrlBody());

    /// <summary>构造指定音频地址的 playurl 响应。</summary>
    /// <param name="baseUrl">主地址。</param>
    /// <param name="backupUrl">可选备用地址。</param>
    /// <returns>HTTP 响应。</returns>
    public static HttpResponseMessage PlayUrl(string baseUrl, string? backupUrl = null)
        => Responses.Json(PlayUrlBody(AudioJson(baseUrl, backupUrl)));

    /// <summary>构造单条 DASH 音频 JSON。</summary>
    /// <param name="baseUrl">主地址。</param>
    /// <param name="backupUrl">可选备用地址。</param>
    /// <param name="id">音质 id。</param>
    /// <param name="bandwidth">带宽。</param>
    /// <returns>JSON 文本。</returns>
    public static string AudioJson(
        string baseUrl,
        string? backupUrl = null,
        int id = 30280,
        long bandwidth = 192000)
        => JsonSerializer.Serialize(new
        {
            id,
            baseUrl,
            backupUrl = backupUrl is null ? Array.Empty<string>() : new[] { backupUrl },
            bandwidth,
            mimeType = "audio/mp4",
        });

    /// <summary>构造包含高低两档音质的 playurl 响应体。</summary>
    /// <param name="audioJson">可选的 audio 数组文本。</param>
    /// <returns>JSON 文本。</returns>
    public static string PlayUrlBody(string? audioJson = null)
        => "{\"code\":0,\"message\":\"0\",\"ttl\":1,\"data\":{\"dash\":{\"audio\":["
           + (audioJson ?? DefaultAudioJson)
           + "]}}}";

    /// <summary>默认 audio 数组：高音质带一个备用地址，低音质无备用。</summary>
    public static string DefaultAudioJson => string.Join(
        ",",
        JsonSerializer.Serialize(new
        {
            id = 30280,
            baseUrl = HighUrl,
            backupUrl = new[] { HighBackupUrl },
            bandwidth = 192000,
            mimeType = "audio/mp4",
        }),
        JsonSerializer.Serialize(new
        {
            id = 30216,
            baseUrl = LowUrl,
            backupUrl = Array.Empty<string>(),
            bandwidth = 64000,
            mimeType = "audio/mp4",
        }));

    /// <summary>构造一个只按路径分发的响应器。</summary>
    /// <param name="view">view 响应。</param>
    /// <param name="playUrl">playurl 响应。</param>
    /// <returns>响应函数。</returns>
    public static Func<string, HttpResponseMessage> Router(
        HttpResponseMessage? view = null,
        HttpResponseMessage? playUrl = null)
        => uri => uri.Contains("/x/web-interface/view", StringComparison.Ordinal)
            ? view ?? View()
            : playUrl ?? PlayUrl();
}
