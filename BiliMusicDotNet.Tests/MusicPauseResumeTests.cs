using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 暂停与恢复：正常恢复不重建流；流结束后文件回调模式从头重建。
/// </summary>
public sealed class MusicPauseResumeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task 暂停期间流结束_恢复时从头重建()
    {
        using var host = MusicTestKit.Create();
        await host.Service.InsertMusicsAsync([MusicResponses.Bv1], cancellationToken: Ct);
        host.Audio.Position = TimeSpan.FromSeconds(30);
        Assert.True(await host.Service.PauseAsync(Ct));
        host.Audio.MarkEnded();

        Assert.True(await host.Service.ResumeAsync(Ct));

        Assert.Equal(MusicPlaybackState.Playing, host.Service.State);
        Assert.Equal(2, host.Audio.Loads.Count);
        Assert.Equal(new Uri(MusicResponses.HighUrl), host.Audio.Loads[1].Url);
        Assert.Equal(2, host.Audio.PlayCount);
    }

    [Fact]
    public async Task 暂停期间收到结束事件_保持暂停且不切歌()
    {
        using var host = MusicTestKit.Create();
        await host.Service.InsertMusicsAsync(
            [MusicResponses.Bv1, MusicResponses.Bv2],
            cancellationToken: Ct);
        Assert.True(await host.Service.PauseAsync(Ct));

        host.Audio.RaiseEnded();
        await Task.Delay(100, Ct);

        Assert.Equal(MusicResponses.Bv1, host.Service.Current?.Bvid);
        Assert.Equal(MusicPlaybackState.Paused, host.Service.State);
        Assert.Single(host.Audio.Loads);
    }
}
