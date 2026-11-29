using System;
using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 歌曲模型：新字段默认值、旧构造兼容与解析后的封面 / UP 主回填。
/// </summary>
public sealed class MusicTrackTests
{
    [Fact]
    public void 新字段都有默认值()
    {
        var track = new MusicTrack("BV1");

        Assert.Null(track.CoverUri);
        Assert.Null(track.OwnerMid);
        Assert.True(track.IsAvailable);
    }

    [Fact]
    public void 旧四参数构造仍兼容()
    {
        var track = new MusicTrack("BV1", "标题", "UP主", TimeSpan.FromSeconds(10));

        Assert.Equal("BV1", track.Bvid);
        Assert.Equal("标题", track.Title);
        Assert.Equal("UP主", track.OwnerName);
        Assert.Equal(TimeSpan.FromSeconds(10), track.Duration);
        Assert.Null(track.CoverUri);
        Assert.Null(track.OwnerMid);
        Assert.True(track.IsAvailable);
    }

    [Fact]
    public async Task 解析成功后回填封面与UP主mid()
    {
        using var host = MusicTestKit.Create();

        await host.Service.InsertMusicsAsync([MusicResponses.Bv1], cancellationToken: TestContext.Current.CancellationToken);

        var track = Assert.Single(host.Service.Playlist);
        Assert.Equal(new Uri("https://i0.hdslb.com/bfs/archive/demo.jpg"), track.CoverUri);
        Assert.Equal((long?)MusicResponses.OwnerMid, track.OwnerMid);
    }

    [Fact]
    public async Task 去重键仍是Bvid()
    {
        using var host = MusicTestKit.Create();

        await host.Service.InsertMusicsAsync(
            [MusicResponses.Bv1, MusicResponses.Bv1],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Single(host.Service.Playlist);
    }
}
