using System.Net.Http;
using BiliMusicDotNet.Models.Exceptions;
using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using ManagedBass;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 真实 BASS 回归：无声音设备 + 本地 HTTP WAV，覆盖结束同步器与自动切歌。
/// </summary>
public sealed class MusicBassEndTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static bool HasBass =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "bass.dll"));

    [Fact]
    public async Task 真实BASS_短曲自然播完触发PlaybackEnded()
    {
        Assert.SkipUnless(HasBass, "缺少 bass.dll；先运行 pwsh -File tools/fetch-bass.ps1");

        using var server = LocalAudioServer.Start(
            ("/short.wav", ShortAudio.Wav(TimeSpan.FromSeconds(2))));
        using var engine = new BassAudioEngine(device: Bass.NoSoundDevice);
        engine.Initialize();
        var ended = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.PlaybackEnded += (_, args) => ended.TrySetResult(args.Generation);
        var generation = engine.Load([new Uri(server.Url("short.wav"))]);
        Assert.True(engine.Duration > TimeSpan.FromSeconds(1.5));

        engine.Play();

        var completed = await Task.WhenAny(ended.Task, Task.Delay(TimeSpan.FromSeconds(15), Ct));
        Assert.Same(ended.Task, completed);
        Assert.Equal(generation, await ended.Task);
        Assert.True(engine.HasEnded);
        Assert.Equal(MusicPlaybackState.Stopped, engine.State);
    }

    [Fact]
    public void 真实BASS_主地址失败回退备用地址()
    {
        Assert.SkipUnless(HasBass, "缺少 bass.dll；先运行 pwsh -File tools/fetch-bass.ps1");

        using var server = LocalAudioServer.Start(
            ("/ok.wav", ShortAudio.Wav(TimeSpan.FromSeconds(2))));
        using var engine = new BassAudioEngine(device: Bass.NoSoundDevice);
        var bad = new Uri("http://127.0.0.1:1/bad.m4s");
        var good = new Uri(server.Url("ok.wav"));

        var generation = engine.Load([bad, good]);

        Assert.True(generation > 0);
        Assert.True(engine.HasStream);
        Assert.True(engine.Duration > TimeSpan.FromSeconds(1.5));
    }

    [Fact]
    public void 真实BASS_全部地址失败_错误只含主机与序号()
    {
        Assert.SkipUnless(HasBass, "缺少 bass.dll；先运行 pwsh -File tools/fetch-bass.ps1");

        using var engine = new BassAudioEngine(device: Bass.NoSoundDevice);

        var exception = Assert.Throws<MusicPlaybackException>(() => engine.Load(
        [
            new Uri("http://127.0.0.1:1/a.m4s?token=secret"),
            new Uri("http://127.0.0.1:2/b.m4s?token=secret"),
        ]));

        Assert.Contains("1/2", exception.Message, StringComparison.Ordinal);
        Assert.Contains("2/2", exception.Message, StringComparison.Ordinal);
        Assert.Contains("127.0.0.1", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("a.m4s", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 真实BASS_第一首播完后自动切到第二首()
    {
        Assert.SkipUnless(HasBass, "缺少 bass.dll；先运行 pwsh -File tools/fetch-bass.ps1");

        using var server = LocalAudioServer.Start(
            ("/one.wav", ShortAudio.Wav(TimeSpan.FromSeconds(1.5))),
            ("/two.wav", ShortAudio.Wav(TimeSpan.FromSeconds(1.5))));
        var handler = new FakeBiliHandler(uri =>
        {
            var second = uri.Contains(
                "bvid=" + MusicResponses.Bv2,
                StringComparison.Ordinal);
            if (uri.Contains("/x/web-interface/view", StringComparison.Ordinal))
            {
                return MusicResponses.View(
                    second ? MusicResponses.Bv2 : MusicResponses.Bv1,
                    duration: 2);
            }

            return MusicResponses.PlayUrl(server.Url(second ? "two.wav" : "one.wav"));
        });
        using var engine = new BassAudioEngine(device: Bass.NoSoundDevice);
        using var service = new MusicService(
            handler,
            engine,
            new FakeCredentialStore(),
            NullLogger<MusicService>.Instance,
            TimeSpan.Zero);

        await service.InsertMusicsAsync([MusicResponses.Bv1, MusicResponses.Bv2], cancellationToken: Ct);

        Assert.Equal(MusicResponses.Bv1, service.Current?.Bvid);
        Assert.Equal(MusicPlaybackState.Playing, service.State);

        await MusicTestKit.WaitUntilAsync(
            () => service.Current?.Bvid == MusicResponses.Bv2
                  && service.State == MusicPlaybackState.Playing,
            TimeSpan.FromSeconds(15));

        Assert.Equal(MusicResponses.Bv2, service.Current?.Bvid);
        Assert.Equal(MusicPlaybackState.Playing, service.State);
    }
}
