using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.Abstracts;

/// <summary>功能入口：向主导航提供一项导航项与路由键。</summary>
public interface IFeatureNavEntry
{
    /// <summary>路由键，用于 <see cref="INavigationService"/>。</summary>
    string RouteKey { get; }

    /// <summary>排序权重，升序。</summary>
    int Order { get; }

    /// <summary>创建导航项；入口是单例，因此每项只创建一次。</summary>
    NavItem CreateNavItem();
}
