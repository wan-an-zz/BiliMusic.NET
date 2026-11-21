using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Exceptions;
using BiliMusicDotNet.Models.Music;
using ManagedBass;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.Services;

/// <summary>
/// 基于 BASS 的输出实现：通过 FileProcedures 按 Range 拉取音频，交给 BASS 解码。
/// </summary>
internal sealed class BassAudioEngine : IAudioEngine
{
    /// <summary>内容接口要求的 Referer。</summary>
    internal const string Referer = "https://www.bilibili.com";

    /// <summary>与登录服务一致的现代桌面浏览器 UA。</summary>
    internal const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/131.0.0.0 Safari/537.36";

    private readonly HttpClient _audioHttp;
    private readonly ILogger? _logger;
    private readonly int _device;

    private int _handle;
    private int _generation;
    private bool _initialized;
    private bool _disposed;
    private bool _hasEnded;
    private SyncProcedure? _endCallback;

    /// <summary>创建引擎。</summary>
    /// <param name="proxy">可选的 HTTP 代理地址；为空时使用系统默认。</param>
    /// <param name="logger">可选日志器，用于记录同步器注册失败这类非致命问题。</param>
    /// <param name="device">BASS 输出设备；测试可传 <see cref="Bass.NoSoundDevice"/>。</param>
    public BassAudioEngine(string? proxy = null, ILogger? logger = null, int device = Bass.DefaultDevice)
    {
        _audioHttp = CreateAudioHttpClient(proxy);
        _logger = logger;
        _device = device;
    }

    /// <inheritdoc />
    public bool HasStream => _handle != 0;

    /// <inheritdoc />
    public bool HasEnded => _hasEnded;

    /// <inheritdoc />
    public int Generation => _generation;

    /// <inheritdoc />
    public MusicPlaybackState State
    {
        get
        {
            if (_handle == 0)
            {
                return MusicPlaybackState.Idle;
            }

            if (_hasEnded)
            {
                return MusicPlaybackState.Stopped;
            }

            return Bass.ChannelIsActive(_handle) switch
            {
                PlaybackState.Playing or PlaybackState.Stalled => MusicPlaybackState.Playing,
                PlaybackState.Paused => MusicPlaybackState.Paused,
                _ => MusicPlaybackState.Stopped,
            };
        }
    }

    /// <inheritdoc />
    public TimeSpan Position
    {
        get
        {
            if (_handle == 0)
            {
                return TimeSpan.Zero;
            }

            var bytes = Bass.ChannelGetPosition(_handle, PositionFlags.Bytes);
            if (bytes <= 0)
            {
                return TimeSpan.Zero;
            }

            var seconds = Bass.ChannelBytes2Seconds(_handle, bytes);
            return seconds <= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(seconds);
        }
    }

    /// <inheritdoc />
    public TimeSpan Duration
    {
        get
        {
            if (_handle == 0)
            {
                return TimeSpan.Zero;
            }

            var bytes = Bass.ChannelGetLength(_handle, PositionFlags.Bytes);
            if (bytes <= 0)
            {
                return TimeSpan.Zero;
            }

            var seconds = Bass.ChannelBytes2Seconds(_handle, bytes);
            return seconds <= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(seconds);
        }
    }

    /// <inheritdoc />
    public event EventHandler<AudioPlaybackEndedEventArgs>? PlaybackEnded;

    /// <inheritdoc />
    public void Initialize()
    {
        ThrowIfDisposed();
        if (_initialized)
        {
            return;
        }

        if (!Bass.Init(_device))
        {
            throw new MusicPlaybackException(
                $"BASS 初始化失败（{Bass.LastError}）。请确认原生库已随程序部署，且系统存在可用的音频输出设备。");
        }

        _initialized = true;
    }

    /// <inheritdoc />
    public long Load(IReadOnlyList<Uri> sources)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            throw new ArgumentException("至少需要一个音频地址。", nameof(sources));
        }

        Initialize();

        Exception? lastError = null;
        for (var index = 0; index < sources.Count; index++)
        {
            try
            {
                return LoadCore(sources[index]);
            }
            catch (Exception ex) when (ex is not ObjectDisposedException)
            {
                lastError = ex;
                _logger?.LogWarning(
                    "音频地址 {Index}/{Total} 建流失败（主机 {Host}）：{Error}",
                    index + 1,
                    sources.Count,
                    sources[index].Host,
                    ex.GetType().Name);
            }
        }

        throw new MusicPlaybackException(FormatFailure(sources), lastError);
    }

    /// <inheritdoc />
    public void Play(bool restart = false)
    {
        ThrowIfDisposed();
        if (_handle == 0)
        {
            throw new MusicPlaybackException("没有可播放的音频流。");
        }

        if (!Bass.ChannelPlay(_handle, restart))
        {
            throw new MusicPlaybackException($"开始播放失败（{Bass.LastError}）。");
        }
    }

    /// <inheritdoc />
    public void Pause()
    {
        ThrowIfDisposed();
        if (_handle == 0)
        {
            throw new MusicPlaybackException("没有可暂停的音频流。");
        }

        if (!Bass.ChannelPause(_handle))
        {
            throw new MusicPlaybackException($"暂停失败（{Bass.LastError}）。");
        }
    }

    /// <inheritdoc />
    public void Unload()
    {
        if (_handle != 0)
        {
            Bass.StreamFree(_handle);
            _handle = 0;
        }

        _generation++;
        _hasEnded = false;
        _endCallback = null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unload();
        PlaybackEnded = null;

        if (_initialized)
        {
            Bass.Free();
            _initialized = false;
        }

        _audioHttp.Dispose();
    }

    private long LoadCore(Uri sourceUri)
    {
        var source = new HttpFileSource(sourceUri.ToString(), _audioHttp);
        try
        {
            source.EnsureLength();
        }
        catch (Exception ex)
        {
            source.Dispose();
            throw new MusicPlaybackException($"获取音频长度失败（{sourceUri.Host}）。", ex);
        }

        var procedures = new FileProcedures
        {
            Close = _ => source.Dispose(),
            Length = _ => source.Length,
            Read = (buffer, length, _) => source.Read(buffer, length),
            Seek = (offset, _) => source.Seek(offset),
        };

        int newHandle;
        try
        {
            newHandle = Bass.CreateStream(StreamSystem.NoBuffer, BassFlags.Default, procedures);
        }
        catch
        {
            source.Dispose();
            throw;
        }

        if (newHandle == 0)
        {
            source.Dispose();
            var detail = source.LastError?.Message;
            throw new MusicPlaybackException(
                detail is null
                    ? $"创建音频流失败（{Bass.LastError}）。"
                    : $"创建音频流失败（{Bass.LastError}）：{detail}");
        }

        var generation = _generation + 1;
        SyncProcedure callback = (_, channel, _, _) =>
        {
            // 第一个参数是同步器句柄，第二个才是频道句柄；只接受本次建流且仍为当前的流。
            if (channel != newHandle || generation != _generation)
            {
                return;
            }

            _hasEnded = true;
            PlaybackEnded?.Invoke(this, new AudioPlaybackEndedEventArgs(generation));
        };

        if (Bass.ChannelSetSync(newHandle, SyncFlags.End, 0, callback) == 0)
        {
            var error = Bass.LastError;
            Bass.StreamFree(newHandle);
            source.Dispose();
            throw new MusicPlaybackException($"注册结束同步器失败（{error}），无法自动切歌。");
        }

        var oldHandle = _handle;
        _handle = newHandle;
        _generation = generation;
        _hasEnded = false;
        _endCallback = callback;

        if (oldHandle != 0)
        {
            Bass.StreamFree(oldHandle);
        }

        return generation;
    }

    private static string FormatFailure(IReadOnlyList<Uri> sources)
    {
        var hosts = string.Join(
            "，",
            sources.Select((uri, index) => $"{index + 1}/{sources.Count}:{uri.Host}"));
        return $"全部 {sources.Count} 个音频地址都无法建流（{hosts}）。";
    }

    private static HttpClient CreateAudioHttpClient(string? proxy)
    {
        var handler = new HttpClientHandler
        {
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
        };

        if (!string.IsNullOrWhiteSpace(proxy))
        {
            var value = proxy.Contains("://", StringComparison.Ordinal) ? proxy : "http://" + proxy;
            handler.Proxy = new WebProxy(value);
            handler.UseProxy = true;
        }

        return new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
    }

    private void ThrowIfDisposed()
        => ObjectDisposedException.ThrowIf(_disposed, this);
}
