namespace BiliMusicDotNet.Models.Music;

/// <summary>播放循环模式。</summary>
public enum PlaybackMode
{
    /// <summary>顺序播放：播完最后一首就停。</summary>
    Sequential,

    /// <summary>列表循环：播完最后一首回到第一首。</summary>
    RepeatAll,

    /// <summary>单曲循环：当前曲目播完重播。</summary>
    RepeatOne,
}
