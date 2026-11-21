using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 主地址与备用地址：引擎按顺序尝试，全部失败才报错，错误不泄露签名地址。
/// </summary>
public sealed class MusicBackupUrlTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task 主地址失败_回退到备用地址()
    {
        using var host = MusicTestKit.Create();
        host.Audio.FailingUrls.Add(MusicResponses.HighUrl);

        await host.Service.InsertMusicsAsync([MusicResponses.Bv1], cancellationToken: Ct);

        Assert.Equal(
            [MusicResponses.HighUrl, MusicResponses.HighBackupUrl],
            host.Audio.AttemptedSources.Select(uri => uri.ToString()));
        Assert.Equal([MusicResponses.HighBackupUrl], host.Audio.LoadedUrls);
        Assert.Equal(MusicPlaybackState.Playing, host.Service.State);
    }

    [Fact]
    public async Task 全部地址失败_返回false且不切换()
    {
        using var host = MusicTestKit.Create();
        await host.Service.InsertMusicsAsync(
            [MusicResponses.Bv1, MusicResponses.Bv2],
            cancellationToken: Ct);
        host.Audio.FailingUrls.Add(MusicResponses.HighUrl);
        host.Audio.FailingUrls.Add(MusicResponses.HighBackupUrl);
        MusicPlaybackFailedEventArgs? failed = null;
        host.Service.PlaybackFailed += (_, args) => failed = args;

        Assert.False(await host.Service.PlayNextAsync(Ct));

        Assert.Equal(MusicResponses.Bv1, host.Service.Current?.Bvid);
        Assert.Equal(MusicPlaybackState.Playing, host.Service.State);
        Assert.NotNull(failed);
        Assert.Equal(MusicResponses.Bv2, failed.Bvid);
        Assert.Contains("cdn.example", failed.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("high.m4s", failed.Message, StringComparison.Ordinal);
    }
}
