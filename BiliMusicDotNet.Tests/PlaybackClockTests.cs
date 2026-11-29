using System;
using System.Collections.Concurrent;
using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 播放进度秒表：定时上报、状态变化补报、去重与释放。
/// </summary>
public sealed class PlaybackClockTests
{
    [Fact]
    public async Task 播放时位置变化按间隔上报()
    {
        var music = new FakeMusicService
        {
            Current = new MusicTrack("BV1"),
            State = MusicPlaybackState.Playing,
        };
        using var clock = new PlaybackClock(music);
        var ticks = new ConcurrentQueue<PlaybackProgress>();
        clock.Tick += (_, p) => ticks.Enqueue(p);

        music.Position = TimeSpan.FromSeconds(1);
        await MusicTestKit.WaitUntilAsync(() => ticks.Any(t => t.Position >= TimeSpan.FromSeconds(1)));

        Assert.Contains(ticks, t => t.State == MusicPlaybackState.Playing && t.Bvid == "BV1");
    }

    [Fact]
    public async Task 字段没变不重复上报()
    {
        var music = new FakeMusicService { State = MusicPlaybackState.Idle };
        using var clock = new PlaybackClock(music);
        var ticks = new ConcurrentQueue<PlaybackProgress>();
        clock.Tick += (_, p) => ticks.Enqueue(p);

        await Task.Delay(350, TestContext.Current.CancellationToken);

        Assert.Empty(ticks);
    }

    [Fact]
    public void 暂停后状态变化立即补报()
    {
        var music = new FakeMusicService
        {
            Current = new MusicTrack("BV1"),
            State = MusicPlaybackState.Playing,
        };
        using var clock = new PlaybackClock(music);
        var ticks = new ConcurrentQueue<PlaybackProgress>();
        clock.Tick += (_, p) => ticks.Enqueue(p);

        music.State = MusicPlaybackState.Paused;
        music.Position = TimeSpan.FromSeconds(5);
        music.RaiseStateChanged();

        Assert.Contains(ticks, t => t.State == MusicPlaybackState.Paused && t.Position == TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void 切歌立即补报新曲目()
    {
        var music = new FakeMusicService
        {
            Current = new MusicTrack("BV1"),
            State = MusicPlaybackState.Playing,
        };
        using var clock = new PlaybackClock(music);
        var ticks = new ConcurrentQueue<PlaybackProgress>();
        clock.Tick += (_, p) => ticks.Enqueue(p);

        music.Current = new MusicTrack("BV2");
        music.RaiseStateChanged();

        Assert.Contains(ticks, t => t.Bvid == "BV2");
    }

    [Fact]
    public void 缓冲状态原样上报()
    {
        var music = new FakeMusicService
        {
            Current = new MusicTrack("BV1"),
            State = MusicPlaybackState.Buffering,
        };
        using var clock = new PlaybackClock(music);
        var ticks = new ConcurrentQueue<PlaybackProgress>();
        clock.Tick += (_, p) => ticks.Enqueue(p);

        music.RaiseStateChanged();

        Assert.Contains(ticks, t => t.State == MusicPlaybackState.Buffering);
    }

    [Fact]
    public void 释放后不再上报()
    {
        var music = new FakeMusicService { Current = new MusicTrack("BV1"), State = MusicPlaybackState.Playing };
        var clock = new PlaybackClock(music);
        var ticks = new ConcurrentQueue<PlaybackProgress>();
        clock.Tick += (_, p) => ticks.Enqueue(p);

        clock.Dispose();
        music.RaiseStateChanged();

        Assert.Empty(ticks);
    }
}
