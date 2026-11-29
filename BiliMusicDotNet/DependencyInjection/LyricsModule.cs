using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>歌词模块：契约批次只提供空骨架，歌词分支往里注册自己的服务。</summary>
public static class LyricsModule
{
    /// <summary>注册歌词所需的服务。</summary>
    public static IServiceCollection AddLyrics(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
