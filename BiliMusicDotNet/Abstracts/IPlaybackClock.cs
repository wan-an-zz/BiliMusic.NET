using System;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Abstracts;

/// <summary>播放进度秒表：播放时周期性上报位置，暂停/停止/切歌时立即补报一次。</summary>
public interface IPlaybackClock : IDisposable
{
    /// <summary>最近一次采集的进度快照。</summary>
    PlaybackProgress Current { get; }

    /// <summary>进度变化时触发；在后台线程触发，订阅方需自行转投界面线程。</summary>
    event EventHandler<PlaybackProgress>? Tick;
}
