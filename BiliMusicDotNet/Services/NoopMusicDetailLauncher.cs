using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Music;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="IMusicDetailLauncher"/> 的占位实现：记录调用并直接完成，让列表的详情入口始终可用。</summary>
public sealed class NoopMusicDetailLauncher(ILogger<NoopMusicDetailLauncher> logger) : IMusicDetailLauncher
{
    /// <inheritdoc />
    public Task OpenAsync(MusicTrack track, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("详情页空实现被调用：{Bvid}", track?.Bvid);
        return Task.CompletedTask;
    }
}
