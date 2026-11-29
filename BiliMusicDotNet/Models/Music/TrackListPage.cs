using System.Collections.Generic;

namespace BiliMusicDotNet.Models.Music;

/// <summary>歌曲列表的一页。</summary>
/// <param name="Items">本页歌曲。</param>
/// <param name="HasMore">是否还有下一页。</param>
/// <param name="TotalCount">结果总数；数据源拿不到时为 <see langword="null"/>。</param>
public sealed record TrackListPage(
    IReadOnlyList<MusicTrack> Items,
    bool HasMore,
    int? TotalCount = null);
