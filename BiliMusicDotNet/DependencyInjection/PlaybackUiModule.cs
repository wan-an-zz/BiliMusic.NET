using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>播放控制界面模块：契约批次只提供空骨架，播放控制分支往里注册自己的服务。</summary>
public static class PlaybackUiModule
{
    /// <summary>注册播放控制界面所需的服务。</summary>
    public static IServiceCollection AddPlaybackUi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
