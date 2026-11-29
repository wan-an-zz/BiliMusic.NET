using System;
using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 播放接口的占位语义：返回固定值、不抛异常、不改变播放状态，供四分支并行开发时对齐签名。
/// </summary>
public sealed class MusicServiceContractTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void 占位属性返回固定值()
    {
        using var host = MusicTestKit.Create();

        Assert.Equal(0.8, host.Service.Volume);
        Assert.Equal(PlaybackMode.Sequential, host.Service.Mode);
        Assert.False(host.Service.IsShuffleEnabled);
        Assert.Same(host.Service.Playlist, host.Service.PlaybackOrder);
    }

    [Fact]
    public async Task 占位方法不抛异常且不改变状态()
    {
        using var host = MusicTestKit.Create();
        await host.Service.InsertMusicsAsync(
            [MusicResponses.Bv1, MusicResponses.Bv2],
            cancellationToken: Ct);

        Assert.False(await host.Service.SeekAsync(TimeSpan.FromSeconds(1), Ct));
        Assert.False(await host.Service.SetVolumeAsync(0.5, Ct));
        await host.Service.SetPlaybackModeAsync(PlaybackMode.RepeatAll, Ct);
        await host.Service.SetShuffleAsync(true, Ct);
        Assert.False(await host.Service.ClearPlaylistAsync(Ct));
        Assert.False(await host.Service.MoveMusicAsync(MusicResponses.Bv1, 1, Ct));
        Assert.False(await host.Service.QueueNextAsync(MusicResponses.Bv2, Ct));

        Assert.Equal(2, host.Service.Playlist.Count);
        Assert.Equal(MusicResponses.Bv1, host.Service.Current?.Bvid);
        Assert.Equal(PlaybackMode.Sequential, host.Service.Mode);
        Assert.False(host.Service.IsShuffleEnabled);
        Assert.Equal(0.8, host.Service.Volume);
    }

    [Fact]
    public void MusicPlaybackState含Buffering()
    {
        Assert.Contains(MusicPlaybackState.Buffering, Enum.GetValues<MusicPlaybackState>());
    }
}
