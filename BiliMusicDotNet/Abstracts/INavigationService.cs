using System;
using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.Abstracts;

/// <summary>导航路由注册与跳转。</summary>
public interface INavigationService
{
    /// <summary>注册一条路由。</summary>
    void Register(string routeKey, NavItem item);

    /// <summary>按路由键跳转；未注册时抛出异常。</summary>
    void NavigateTo(string routeKey);

    /// <summary>跳转请求触发时发出目标导航项。</summary>
    event EventHandler<NavItem>? Requested;
}

/// <summary>内置导航路由键。</summary>
public static class NavigationRoutes
{
    public const string Recommendation = "recommendation";
    public const string Favorites = "favorites";
    public const string About = "about";
}
