using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.ViewModels.Navigation;

/// <summary>内置的"推荐"入口。</summary>
public sealed class RecommendationNavEntry(RecommendationPageViewModel page) : IFeatureNavEntry
{
    /// <inheritdoc />
    public string RouteKey => NavigationRoutes.Recommendation;

    /// <inheritdoc />
    public int Order => 100;

    /// <inheritdoc />
    public NavItem CreateNavItem() => new()
    {
        Label = "推荐",
        Icon = NavIcon.Resolve(NavIcon.Recommendation),
        Group = NavGroup.B,
        Content = page,
    };
}
