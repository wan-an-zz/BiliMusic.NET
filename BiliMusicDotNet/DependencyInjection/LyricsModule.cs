using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>歌词功能的服务注册入口；功能实现后把服务加在这里。</summary>
public static class LyricsModule
{
    /// <summary>注册歌词所需的服务。</summary>
    public static IServiceCollection AddLyrics(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
