using System;
using System.Globalization;
using Avalonia.Media.Imaging;
using BiliMusicDotNet.Models.Music;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BiliMusicDotNet.ViewModels;

/// <summary>共享歌曲列表的一行：只做展示，播放 / 入队等命令在列表视图模型上。</summary>
public sealed partial class TrackRowViewModel(MusicTrack track) : ViewModelBase
{
    /// <summary>原始歌曲数据。</summary>
    public MusicTrack Track { get; } = track;

    /// <summary>BV 号。</summary>
    public string Bvid => Track.Bvid;

    /// <summary>标题；未解析时退回 BV 号。</summary>
    public string Title => string.IsNullOrWhiteSpace(Track.Title) ? Track.Bvid : Track.Title!;

    /// <summary>UP 主昵称。</summary>
    public string OwnerName => Track.OwnerName ?? string.Empty;

    /// <summary>时长文本；未知时为空串。</summary>
    public string DurationText => FormatDuration(Track.Duration);

    /// <summary>封面地址。</summary>
    public Uri? CoverUri => Track.CoverUri;

    /// <summary>是否可播放；失效稿件整行置灰、按钮禁用。</summary>
    public bool IsAvailable => Track.IsAvailable;

    /// <summary>封面位图；由列表视图模型异步填充。</summary>
    [ObservableProperty]
    private Bitmap? _cover;

    /// <summary>是否为当前播放曲目。</summary>
    [ObservableProperty]
    private bool _isCurrent;

    private static string FormatDuration(TimeSpan? duration)
    {
        if (duration is not { } value || value <= TimeSpan.Zero)
        {
            return string.Empty;
        }

        return value.TotalHours >= 1
            ? value.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : value.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }
}
