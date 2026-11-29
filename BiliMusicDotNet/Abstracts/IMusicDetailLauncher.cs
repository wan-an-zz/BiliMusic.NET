using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Abstracts;

/// <summary>详情页入口：把一首歌压到详情页上，不打断正在播放的内容。</summary>
public interface IMusicDetailLauncher
{
    /// <summary>打开某首歌的详情页。</summary>
    /// <param name="track">目标歌曲。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task OpenAsync(MusicTrack track, CancellationToken cancellationToken = default);
}
