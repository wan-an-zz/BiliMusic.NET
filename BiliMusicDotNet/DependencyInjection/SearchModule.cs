using System;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

/// <summary>搜索模块：契约批次只提供空骨架，搜索分支往里注册自己的服务。</summary>
public static class SearchModule
{
    /// <summary>注册搜索所需的服务。</summary>
    public static IServiceCollection AddSearch(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
