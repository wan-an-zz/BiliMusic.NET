using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Music;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="IMusicDetailLauncher"/> 的空实现：只记日志，避免六个分支在播放控制合入前编译不过。</summary>
public sealed class NoopMusicDetailLauncher(ILogger<NoopMusicDetailLauncher> logger) : IMusicDetailLauncher
{
    /// <inheritdoc />
    public Task OpenAsync(MusicTrack track, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("详情页空实现被调用：{Bvid}", track?.Bvid);
        return Task.CompletedTask;
    }
}
