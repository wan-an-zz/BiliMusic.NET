using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>收藏夹功能的服务注册入口；功能实现后把服务加在这里。</summary>
public static class FavoritesModule
{
    /// <summary>注册收藏夹所需的服务。</summary>
    public static IServiceCollection AddFavorites(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
