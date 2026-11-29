using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Models.Settings;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 播放服务与设置的接入：未注入时跳过、构造时读一次、Changed 按 Key 分流。
/// </summary>
public sealed class MusicServiceSettingsTests
{
    [Fact]
    public void 未注入设置服务时用占位默认值()
    {
        using var host = MusicTestKit.Create();

        Assert.Equal(0.8, host.Service.Volume);
        Assert.Equal(PlaybackMode.Sequential, host.Service.Mode);
        Assert.False(host.Service.IsShuffleEnabled);
    }

    [Fact]
    public void 构造时读入三项默认值()
    {
        var settings = new FakeSettingsService();
        settings.Set(MusicSettings.DefaultVolume, 0.5);
        settings.Set(MusicSettings.Mode, PlaybackMode.RepeatAll);
        settings.Set(MusicSettings.Shuffle, true);

        using var host = MusicTestKit.Create(settings: settings);

        Assert.Equal(0.5, host.Service.Volume);
        Assert.Equal(PlaybackMode.RepeatAll, host.Service.Mode);
        Assert.True(host.Service.IsShuffleEnabled);
    }

    [Fact]
    public void 默认音量启动时被夹到0到1()
    {
        var settings = new FakeSettingsService();
        settings.Set(MusicSettings.DefaultVolume, 5);

        using var host = MusicTestKit.Create(settings: settings);

        Assert.Equal(1, host.Service.Volume);
    }

    [Fact]
    public void Changed按Key分流()
    {
        var settings = new FakeSettingsService();
        using var host = MusicTestKit.Create(settings: settings);

        settings.Set(MusicSettings.Mode, PlaybackMode.RepeatOne);
        Assert.Equal(PlaybackMode.RepeatOne, host.Service.Mode);

        settings.Set(MusicSettings.Shuffle, true);
        Assert.True(host.Service.IsShuffleEnabled);

        // 默认音量只在启动时应用，运行期改设置不影响当前音量。
        settings.Set(MusicSettings.DefaultVolume, 0.2);
        Assert.Equal(0.8, host.Service.Volume);
    }

    [Fact]
    public void 五参数位置调用仍然可编译()
    {
        using var service = new MusicService(
            new FakeBiliHandler(MusicResponses.Router()),
            new FakeAudioEngine(),
            new FakeCredentialStore(),
            NullLogger<MusicService>.Instance,
            TimeSpan.FromMinutes(1));

        Assert.Equal(PlaybackMode.Sequential, service.Mode);
    }
}
