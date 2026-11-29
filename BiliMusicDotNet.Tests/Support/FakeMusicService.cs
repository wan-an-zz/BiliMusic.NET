using System;
using System.Collections.Generic;
using System.Linq;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>
/// 内存版 <see cref="IMusicService"/>：进度、状态与列表都可直接改写，并可手动触发状态事件。
/// </summary>
internal sealed class FakeMusicService : IMusicService
{
    public IReadOnlyList<MusicTrack> Playlist { get; set; } = [];

    public MusicTrack? Current { get; set; }

    public MusicPlaybackState State { get; set; } = MusicPlaybackState.Idle;

    public TimeSpan Position { get; set; }

    public TimeSpan Duration { get; set; }

    public double Volume { get; set; } = 0.8;

    public PlaybackMode Mode { get; set; } = PlaybackMode.Sequential;

    public bool IsShuffleEnabled { get; set; }

    public IReadOnlyList<MusicTrack> PlaybackOrder => Playlist;

    public event EventHandler<MusicStateChangedEventArgs>? StateChanged;

#pragma warning disable CS0067
    public event EventHandler<MusicPlaybackFailedEventArgs>? PlaybackFailed;
#pragma warning restore CS0067

    /// <summary>按顺序记录的插入请求。</summary>
    public List<IReadOnlyList<string>> Inserted { get; } = [];

    /// <summary>按顺序记录的替换请求。</summary>
    public List<IReadOnlyList<string>> Replaced { get; } = [];

    /// <summary>按顺序记录的下一首播放请求。</summary>
    public List<string> QueuedNext { get; } = [];

    /// <summary>按顺序记录的播放请求。</summary>
    public List<string> Played { get; } = [];

    /// <summary>手动触发一次状态变化事件。</summary>
    public void RaiseStateChanged()
        => StateChanged?.Invoke(this, new MusicStateChangedEventArgs(Playlist, Current, State));

    public Task InsertMusicsAsync(IEnumerable<string> bvs, bool isBeginning = false, CancellationToken cancellationToken = default)
    {
        Inserted.Add(bvs.ToList());
        return Task.CompletedTask;
    }

    public Task ReplacePlaylistAsync(IEnumerable<string> bvs, CancellationToken cancellationToken = default)
    {
        Replaced.Add(bvs.ToList());
        return Task.CompletedTask;
    }

    public Task<bool> SelectMusicAsync(string bvid, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> TogglePlayPauseAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task RemoveMusicsAsync(IEnumerable<string> bvs, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> PauseAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> ResumeAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> PlayNextAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> PlayPreviousAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> PlayPlaylistMusicAsync(string bvid, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> PlayMusicAsync(string bvid, CancellationToken cancellationToken = default)
    {
        Played.Add(bvid);
        return Task.FromResult(true);
    }

    public Task<bool> InsertAndPlayAsync(IEnumerable<string> bvs, PlaylistInsertPosition position, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    public Task<bool> SeekAsync(TimeSpan position, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> SetVolumeAsync(double volume, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task SetPlaybackModeAsync(PlaybackMode mode, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SetShuffleAsync(bool enabled, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> ClearPlaylistAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> MoveMusicAsync(string bvid, int newIndex, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> QueueNextAsync(string bvid, CancellationToken cancellationToken = default)
    {
        QueuedNext.Add(bvid);
        return Task.FromResult(true);
    }

    public void Dispose()
    {
    }
}
