using System;

namespace BiliMusicDotNet.Tools.MusicProbe;

/// <summary>等待自然播完的时间预算。</summary>
internal static class ProbeBudget
{
    /// <summary>曲目结束后的余量，覆盖事件派发与切歌。</summary>
    public static readonly TimeSpan WaitEndMargin = TimeSpan.FromSeconds(15);

    /// <summary>计算等待预算；已知时长时绝不短于时长加余量。</summary>
    /// <param name="duration">当前曲目时长；未知时为零。</param>
    /// <param name="configured">命令行给的外层超时。</param>
    /// <returns>实际等待预算。</returns>
    public static TimeSpan ResolveWaitEndBudget(TimeSpan duration, TimeSpan configured)
    {
        if (duration <= TimeSpan.Zero)
        {
            return configured;
        }

        var required = duration + WaitEndMargin;
        return required > configured ? required : configured;
    }
}
