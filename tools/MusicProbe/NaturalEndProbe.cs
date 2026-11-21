using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using ManagedBass;

namespace BiliMusicDotNet.Tools.MusicProbe;

/// <summary>用本地短 WAV 验证 BASS 结束同步器与 PlaybackEnded 事件。</summary>
internal static class NaturalEndProbe
{
    /// <summary>播放一段两秒音频并等待结束事件。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>事件在超时前触发时为 <see langword="true"/>。</returns>
    public static async Task<bool> RunAsync(CancellationToken ct)
    {
        using var server = LocalAudioServer.Start(
            ("/short.wav", ShortAudio.Wav(TimeSpan.FromSeconds(2))));
        using var engine = new BassAudioEngine(device: Bass.NoSoundDevice);
        engine.Initialize();
        var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.PlaybackEnded += (_, _) => ended.TrySetResult(true);
        engine.Load([new Uri(server.Url("short.wav"))]);
        engine.Play();

        var completed = await Task.WhenAny(ended.Task, Task.Delay(TimeSpan.FromSeconds(15), ct));
        return ReferenceEquals(completed, ended.Task);
    }
}
