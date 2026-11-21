using BiliMusicDotNet.Tools.MusicProbe;

namespace BiliMusicDotNet.Tests;

/// <summary>探针的纯逻辑：断言结果到退出码、等待自然播完的预算。</summary>
public sealed class MusicProbeLogicTests
{
    [Fact]
    public void 诊断存在失败_返回1()
    {
        Assert.Equal(ProbeExitCodes.AssertionFailed, ProbeExitCodes.FromChecks(3, 4));
        Assert.Equal(ProbeExitCodes.AssertionFailed, ProbeExitCodes.FromChecks(0, 0));
        Assert.Equal(ProbeExitCodes.Success, ProbeExitCodes.FromChecks(4, 4));
    }

    [Fact]
    public void 等待预算_不短于曲目时长加余量()
    {
        var duration = TimeSpan.FromSeconds(275);

        Assert.Equal(
            TimeSpan.FromSeconds(290),
            ProbeBudget.ResolveWaitEndBudget(duration, TimeSpan.FromSeconds(120)));
        Assert.Equal(
            TimeSpan.FromSeconds(600),
            ProbeBudget.ResolveWaitEndBudget(duration, TimeSpan.FromSeconds(600)));
        Assert.Equal(
            TimeSpan.FromSeconds(120),
            ProbeBudget.ResolveWaitEndBudget(TimeSpan.Zero, TimeSpan.FromSeconds(120)));
    }
}
