using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>搜索功能的服务注册入口；功能实现后把服务加在这里。</summary>
public static class SearchModule
{
    /// <summary>注册搜索所需的服务。</summary>
    public static IServiceCollection AddSearch(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
