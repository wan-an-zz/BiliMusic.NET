using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>记录被打开过的详情页，不碰真实导航。</summary>
internal sealed class FakeMusicDetailLauncher : IMusicDetailLauncher
{
    /// <summary>按顺序记录打开过的歌曲。</summary>
    public List<MusicTrack> Opened { get; } = [];

    /// <inheritdoc />
    public Task OpenAsync(MusicTrack track, CancellationToken cancellationToken = default)
    {
        Opened.Add(track);
        return Task.CompletedTask;
    }
}
