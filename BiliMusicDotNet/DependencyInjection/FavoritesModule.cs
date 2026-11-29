using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>收藏夹模块：契约批次只提供空骨架，收藏夹分支往里注册自己的服务。</summary>
public static class FavoritesModule
{
    /// <summary>注册收藏夹所需的服务。</summary>
    public static IServiceCollection AddFavorites(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
