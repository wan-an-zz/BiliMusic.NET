using System;
using BiliMusicDotNet.Models.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>播放控制界面的服务注册入口：先登记播放设置，控制岛等界面服务后续加在这里。</summary>
public static class PlaybackUiModule
{
    /// <summary>注册播放控制界面所需的服务。</summary>
    public static IServiceCollection AddPlaybackUi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // 播放设置的键与分区由播放模块声明，设置页据此生成编辑项。
        services.AddSettings(
            MusicSettings.Section,
            MusicSettings.DefaultVolume,
            MusicSettings.Mode,
            MusicSettings.Shuffle,
            MusicSettings.HistoryLimit);

        return services;
    }
}
