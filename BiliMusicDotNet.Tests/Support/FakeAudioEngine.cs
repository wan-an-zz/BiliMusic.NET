using System;
using System.Collections.Generic;
using System.Linq;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Exceptions;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>
/// 内存音频引擎：记录每次建流的地址与尝试顺序，并可手动触发播完事件。
/// </summary>
internal sealed class FakeAudioEngine : IAudioEngine
{
    /// <summary>建流成功的调用记录。</summary>
    public List<LoadCall> Loads { get; } = [];

    /// <summary>按顺序记录的每次地址尝试，包含失败的地址。</summary>
    public List<Uri> AttemptedSources { get; } = [];

    /// <summary>命中集合的地址会建流失败，用于模拟主地址失效。</summary>
    public HashSet<string> FailingUrls { get; } = new(StringComparer.Ordinal);

    /// <summary>下次 Load 整体抛出的异常；为空表示成功。</summary>
    public Queue<Exception> LoadFailures { get; } = new();

    /// <summary>Initialize 被调用的次数。</summary>
    public int InitializeCount { get; private set; }

    /// <summary>Play 被调用的次数。</summary>
    public int PlayCount { get; private set; }

    /// <summary>按顺序记录的建流成功地址。</summary>
    public IReadOnlyList<string> LoadedUrls => Loads.Select(call => call.Url.ToString()).ToArray();

    /// <summary>Dispose 是否已调用。</summary>
    public bool Disposed { get; private set; }

    /// <inheritdoc />
    public bool HasStream { get; private set; }

    /// <inheritdoc />
    public bool HasEnded { get; private set; }

    /// <inheritdoc />
    public int Generation { get; private set; }

    /// <inheritdoc />
    public MusicPlaybackState State { get; private set; } = MusicPlaybackState.Idle;

    /// <inheritdoc />
    public TimeSpan Position { get; set; }

    /// <inheritdoc />
    public TimeSpan Duration { get; set; }

    /// <inheritdoc />
    public event EventHandler<AudioPlaybackEndedEventArgs>? PlaybackEnded;

    /// <inheritdoc />
    public void Initialize() => InitializeCount++;

    /// <inheritdoc />
    public long Load(IReadOnlyList<Uri> sources)
    {
        if (LoadFailures.Count > 0)
        {
            throw LoadFailures.Dequeue();
        }

        List<string>? failures = null;
        for (var index = 0; index < sources.Count; index++)
        {
            var uri = sources[index];
            AttemptedSources.Add(uri);
            if (FailingUrls.Contains(uri.ToString()))
            {
                failures ??= [];
                failures.Add($"{index + 1}/{sources.Count}:{uri.Host}");
                continue;
            }

            Loads.Add(new LoadCall(uri));
            Generation++;
            HasStream = true;
            HasEnded = false;
            State = MusicPlaybackState.Stopped;
            Position = TimeSpan.Zero;
            return Generation;
        }

        var detail = failures is null ? string.Empty : string.Join("，", failures);
        throw new MusicPlaybackException(
            $"全部 {sources.Count} 个音频地址都无法建流（{detail}）。");
    }

    /// <inheritdoc />
    public void Play(bool restart = false)
    {
        if (!HasStream)
        {
            throw new MusicPlaybackException("没有可播放的音频流。");
        }

        PlayCount++;
        State = MusicPlaybackState.Playing;
    }

    /// <inheritdoc />
    public void Pause()
    {
        if (!HasStream)
        {
            throw new MusicPlaybackException("没有可暂停的音频流。");
        }

        State = MusicPlaybackState.Paused;
    }

    /// <inheritdoc />
    public void Unload()
    {
        HasStream = false;
        HasEnded = false;
        State = MusicPlaybackState.Idle;
        Generation++;
        Position = TimeSpan.Zero;
    }

    /// <summary>模拟当前流自然播完。</summary>
    public void RaiseEnded()
    {
        HasEnded = true;
        State = MusicPlaybackState.Stopped;
        PlaybackEnded?.Invoke(this, new AudioPlaybackEndedEventArgs(Generation));
    }

    /// <summary>用指定代次触发播完事件，用于验证迟到事件被忽略。</summary>
    /// <param name="generation">事件代次。</param>
    public void RaiseEnded(int generation)
        => PlaybackEnded?.Invoke(this, new AudioPlaybackEndedEventArgs(generation));

    /// <summary>把引擎标记为已结束但不触发事件，用于模拟暂停期间的连接中断。</summary>
    public void MarkEnded()
    {
        HasEnded = true;
        State = MusicPlaybackState.Stopped;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Disposed = true;
        HasStream = false;
        HasEnded = false;
        State = MusicPlaybackState.Idle;
        Generation++;
        PlaybackEnded = null;
    }

    /// <summary>一次成功的建流记录。</summary>
    /// <param name="Url">实际建流使用的地址。</param>
    public sealed record LoadCall(Uri Url);
}
