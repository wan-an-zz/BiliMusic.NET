using System;

namespace BiliMusicDotNet.Models.Music;

/// <summary>某一时刻的播放进度快照，由进度服务周期性上报。</summary>
/// <param name="Bvid">当前曲目 BV 号；没有时为 <see langword="null"/>。</param>
/// <param name="Position">当前播放位置。</param>
/// <param name="Duration">当前曲目总时长；未知时为零。</param>
/// <param name="State">播放状态（含 <see cref="MusicPlaybackState.Buffering"/>，原样透传）。</param>
/// <param name="CapturedAt">快照采集时刻。</param>
public sealed record PlaybackProgress(
    string? Bvid,
    TimeSpan Position,
    TimeSpan Duration,
    MusicPlaybackState State,
    DateTimeOffset CapturedAt);
