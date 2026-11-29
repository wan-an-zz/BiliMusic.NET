using System;
using System.Collections.Generic;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="INavigationService"/> 的默认实现：内存路由表。</summary>
public sealed class NavigationService : INavigationService
{
    private readonly Dictionary<string, NavItem> _routes = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public event EventHandler<NavItem>? Requested;

    /// <inheritdoc />
    public void Register(string routeKey, NavItem item)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(routeKey);
        ArgumentNullException.ThrowIfNull(item);
        _routes[routeKey] = item;
    }

    /// <inheritdoc />
    public void NavigateTo(string routeKey)
    {
        if (!_routes.TryGetValue(routeKey, out var item))
        {
            throw new InvalidOperationException("未注册的导航路由：" + routeKey);
        }

        Requested?.Invoke(this, item);
    }
}
