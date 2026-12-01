using System;
using System.Threading;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="IPlaybackClock"/> 的默认实现：每 100 毫秒采集一次进度，只在快照真的变化时上报。
/// </summary>
/// <remarks>
/// 事件在后台线程触发，订阅方需自行转投界面线程。
/// </remarks>
public sealed class PlaybackClock : IPlaybackClock
{
    private static readonly TimeSpan PositionTolerance = TimeSpan.FromMilliseconds(1);

    private readonly IMusicService _music;
    private readonly Timer _timer;
    private readonly object _gate = new();
    private PlaybackProgress _current;
    private int _sampling;
    private int _disposed;

    /// <summary>由容器创建。</summary>
    /// <param name="music">读取进度与状态的播放服务。</param>
    public PlaybackClock(IMusicService music)
    {
        _music = music ?? throw new ArgumentNullException(nameof(music));
        _current = Capture();
        _music.StateChanged += OnStateChanged;
        _timer = new Timer(OnTimerTick, null, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100));
    }

    /// <inheritdoc />
    public PlaybackProgress Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler<PlaybackProgress>? Tick;

    /// <inheritdoc />
    public void Dispose()
    {
        Interlocked.Exchange(ref _disposed, 1);
        _timer.Dispose();
        _music.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged(object? sender, MusicStateChangedEventArgs e)
    {
        // 状态变化（暂停/切歌/缓冲）时立刻补报，不管快照字段有没有变。
        Publish(Capture());
    }

    private void OnTimerTick(object? state)
    {
        if (Volatile.Read(ref _disposed) == 1)
        {
            return;
        }

        if (Interlocked.Exchange(ref _sampling, 1) == 1)
        {
            return;
        }

        try
        {
            var progress = Capture();
            if (ShouldPublish(_current, progress))
            {
                Publish(progress);
            }
        }
        finally
        {
            Volatile.Write(ref _sampling, 0);
        }
    }

    private PlaybackProgress Capture()
    {
        if (Volatile.Read(ref _disposed) == 1)
        {
            return Current;
        }

        var current = _music.Current;
        return new PlaybackProgress(
            current?.Bvid,
            _music.Position,
            _music.Duration,
            _music.State,
            DateTimeOffset.UtcNow);
    }

    private void Publish(PlaybackProgress progress)
    {
        if (Volatile.Read(ref _disposed) == 1)
        {
            return;
        }

        lock (_gate)
        {
            _current = progress;
        }

        Tick?.Invoke(this, progress);
    }

    private static bool ShouldPublish(PlaybackProgress previous, PlaybackProgress next)
    {
        if (!string.Equals(previous.Bvid, next.Bvid, StringComparison.Ordinal))
        {
            return true;
        }

        if (previous.State != next.State)
        {
            return true;
        }

        if (previous.Duration != next.Duration)
        {
            return true;
        }

        return Math.Abs((previous.Position - next.Position).TotalMilliseconds) > 1;
    }
}
