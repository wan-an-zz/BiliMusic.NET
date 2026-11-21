using System.Net.Http;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using ManagedBass;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tools.MusicProbe;

/// <summary>
/// BASS 建流诊断：用 FileProcedures 分别尝试 NoBuffer 与 Buffer，并验证短曲自然结束。
/// </summary>
internal static class Diagnose
{
    /// <summary>执行诊断并返回退出码。</summary>
    /// <param name="options">命令行选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>0 全部通过，1 有断言失败，2 基础设施失败。</returns>
    public static async Task<int> RunAsync(ProbeOptions options, CancellationToken ct)
    {
        Console.WriteLine("== BASS FileProcedures 建流诊断 ==");
        var passed = 0;
        var failed = 0;

        Console.WriteLine("   真实 BASS 短曲自然结束（无声音设备）");
        if (await NaturalEndProbe.RunAsync(ct))
        {
            passed++;
            Console.WriteLine("   PASS  短曲播完触发结束回调");
        }
        else
        {
            failed++;
            Console.WriteLine("   FAIL  短曲播完未触发结束回调");
        }

        string url;
        if (options.Url is not null)
        {
            url = options.Url.ToString();
            Console.WriteLine($"地址：{url}");
        }
        else
        {
            using var service = new MusicService(
                ProbeHttp.CreateHandler(options.Proxy),
                new FakeAudioEngine(),
                new FakeCredentialStore(),
                NullLogger<MusicService>.Instance,
                TimeSpan.FromMinutes(5));

            var info = await service.GetPlaybackUrlAsync(options.Bvs[0], ct);
            url = info.Url.ToString();
            Console.WriteLine($"BV：{info.Track.Bvid}");
            Console.WriteLine($"地址：{url[..Math.Min(120, url.Length)]}…（{url.Length} 字符）");
        }

        if (!Bass.Init(Bass.NoSoundDevice))
        {
            Console.WriteLine($"BASS 初始化失败：{Bass.LastError}");
            return ProbeExitCodes.Infrastructure;
        }

        using var http = new HttpClient(ProbeHttp.CreateHandler(options.Proxy))
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        try
        {
            Count(TrySource("NoBuffer + Default", url, http, StreamSystem.NoBuffer, BassFlags.Default));
            Count(TrySource("NoBuffer + Prescan", url, http, StreamSystem.NoBuffer, BassFlags.Prescan));
            Count(TrySource("Buffer + Default", url, http, StreamSystem.Buffer, BassFlags.Default));
        }
        finally
        {
            Bass.Free();
        }

        return ProbeExitCodes.FromChecks(passed, passed + failed);

        void Count(bool ok)
        {
            if (ok)
            {
                passed++;
            }
            else
            {
                failed++;
            }
        }
    }

    private static bool TrySource(
        string name,
        string url,
        HttpClient http,
        StreamSystem system,
        BassFlags flags)
    {
        var source = new HttpFileSource(url, http);
        try
        {
            source.EnsureLength();
            var procedures = new FileProcedures
            {
                Close = _ => source.Dispose(),
                Length = _ => source.Length,
                Read = (buffer, length, _) => source.Read(buffer, length),
                Seek = (offset, _) => source.Seek(offset),
            };

            var handle = Bass.CreateStream(system, flags, procedures);
            if (handle == 0)
            {
                Console.WriteLine($"   FAIL  {name,-22} {Bass.LastError}  长度={source.Length}  {source.LastError?.Message}");
                source.Dispose();
                return false;
            }

            Bass.ChannelGetInfo(handle, out var channelInfo);
            var bytes = Bass.ChannelGetLength(handle, PositionFlags.Bytes);
            var length = bytes > 0
                ? $"{bytes} bytes / {Bass.ChannelBytes2Seconds(handle, bytes):0.0}s"
                : "时长未知（分片 MP4 需播放到结尾才能确定）";
            Console.WriteLine(
                $"   PASS  {name,-22} {channelInfo.Frequency}Hz/{channelInfo.Channels}ch {length}");
            Bass.StreamFree(handle);
            return true;
        }
        catch (Exception ex)
        {
            source.Dispose();
            Console.WriteLine($"   FAIL  {name,-22} {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }
}
