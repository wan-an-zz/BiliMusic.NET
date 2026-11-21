using System.Net.Http;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using ManagedBass;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tools.MusicProbe;

/// <summary>
/// BASS 建流诊断：用 FileProcedures 分别尝试 NoBuffer 与 Buffer，确认 m4s 分片可解析。
/// </summary>
internal static class Diagnose
{
    public static async Task<int> RunAsync(ProbeOptions options, CancellationToken ct)
    {
        Console.WriteLine("== BASS FileProcedures 建流诊断 ==");
        string url;
        if (options.Url is not null)
        {
            url = options.Url.ToString();
            Console.WriteLine($"地址：{url}");
        }
        else
        {
            var handler = new HttpClientHandler();
            using var service = new MusicService(
                handler,
                new FakeAudioEngine(),
                new FakeCredentialStore(),
                NullLogger<MusicService>.Instance,
                TimeSpan.FromMinutes(5));

            var info = await service.GetPlaybackUrlAsync(options.Bvs[0], ct);
            url = info.Url.ToString();
            Console.WriteLine($"BV：{info.Track.Bvid}");
            Console.WriteLine($"地址：{url[..Math.Min(120, url.Length)]}…（{url.Length} 字符）");
        }

        if (!Bass.Init())
        {
            Console.WriteLine($"BASS 初始化失败：{Bass.LastError}");
            return 2;
        }

        Bass.NetPreBuffer = 5;
        using var http = new HttpClient(new HttpClientHandler
        {
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.None,
        })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        try
        {
            TrySource("NoBuffer + Default", url, http, StreamSystem.NoBuffer, BassFlags.Default);
            TrySource("NoBuffer + Prescan", url, http, StreamSystem.NoBuffer, BassFlags.Prescan);
            TrySource("Buffer + Default", url, http, StreamSystem.Buffer, BassFlags.Default);
        }
        finally
        {
            Bass.Free();
        }

        return 0;
    }

    private static void TrySource(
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
                return;
            }

            Bass.ChannelGetInfo(handle, out var channelInfo);
            var length = Bass.ChannelGetLength(handle);
            Console.WriteLine(
                $"   PASS  {name,-22} {channelInfo.Frequency}Hz/{channelInfo.Channels}ch length={length} bytes");
            Bass.StreamFree(handle);
        }
        catch (Exception ex)
        {
            source.Dispose();
            Console.WriteLine($"   FAIL  {name,-22} {ex.GetType().Name}: {ex.Message}");
        }
    }
}
