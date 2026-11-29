using System;
using BiliMusicDotNet.Models.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>把设置分区与定义注册为单例的扩展方法。</summary>
public static class SettingRegistrationExtensions
{
    /// <summary>注册一个分区与其下的定义；键唯一与分区存在的校验由 <c>SettingsService</c> 构造时做。</summary>
    public static IServiceCollection AddSettings(
        this IServiceCollection services,
        SettingSectionDefinition section,
        params ISettingDefinition[] definitions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(definitions);

        services.AddSingleton(section);

        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            services.AddSingleton(definition);
        }

        return services;
    }
}
