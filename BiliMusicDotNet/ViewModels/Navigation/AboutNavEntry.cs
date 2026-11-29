using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.ViewModels.Navigation;

/// <summary>内置的"关于"入口。</summary>
public sealed class AboutNavEntry(AboutPageViewModel page) : IFeatureNavEntry
{
    /// <inheritdoc />
    public string RouteKey => NavigationRoutes.About;

    /// <inheritdoc />
    public int Order => 900;

    /// <inheritdoc />
    public NavItem CreateNavItem() => new()
    {
        Label = "关于",
        Icon = NavIcon.Resolve(NavIcon.About),
        Group = NavGroup.A,
        Content = page,
    };
}
