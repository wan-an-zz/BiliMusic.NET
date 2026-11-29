using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels;
using BiliMusicDotNet.ViewModels.Navigation;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 主导航项全部来自功能入口：排序、路由注册、每入口只建一项，且不再直接注入页面视图模型。
/// </summary>
public sealed class MainViewModelNavigationTests
{
    [AvaloniaFact]
    public void AllViews按入口Order排序()
    {
        var main = NewMain(out _, out _, out _);

        Assert.Equal(["推荐", "关于"], main.AllViews.Select(item => item.Label).ToArray());
    }

    [AvaloniaFact]
    public void 全部导航项来自入口且每入口只建一项()
    {
        var entry = new StubNavEntry(5, "自定义");
        var main = NewMain(out _, out _, out _, [entry]);

        var item = Assert.Single(main.AllViews);
        Assert.Equal("自定义", item.Label);
        Assert.Equal(1, entry.CreateCount);
    }

    [AvaloniaFact]
    public void 每条入口的路由都注册了()
    {
        var main = NewMain(out _, out var navigation, out _);
        var received = new List<NavItem>();
        navigation.Requested += (_, item) => received.Add(item);

        navigation.NavigateTo(NavigationRoutes.Recommendation);
        navigation.NavigateTo(NavigationRoutes.About);

        Assert.Equal(2, received.Count);
        Assert.Equal(
            main.AllViews.Select(item => item.Label).ToArray(),
            received.Select(item => item.Label).ToArray());
    }

    [AvaloniaFact]
    public void 构造参数不再包含页面视图模型()
    {
        var parameterTypes = typeof(MainViewModel)
            .GetConstructors()
            .Single()
            .GetParameters()
            .Select(parameter => parameter.ParameterType)
            .ToArray();

        Assert.DoesNotContain(typeof(RecommendationPageViewModel), parameterTypes);
        Assert.DoesNotContain(typeof(AboutPageViewModel), parameterTypes);
        Assert.Contains(typeof(IEnumerable<IFeatureNavEntry>), parameterTypes);
    }

    private static MainViewModel NewMain(
        out PageNavigator navigator,
        out NavigationService navigation,
        out SettingViewModel settings,
        IFeatureNavEntry[]? entries = null)
    {
        navigator = new PageNavigator();
        navigation = new NavigationService();
        settings = new SettingViewModel(new FakeSettingsService(), navigator);

        var login = new HeadlessServices.StubLoginService();
        var recommendation = new RecommendationPageViewModel();
        var about = new AboutPageViewModel(login, WeakReferenceMessenger.Default, settings);

        return new MainViewModel(
            NullLogger<MainViewModel>.Instance,
            login,
            navigator,
            navigation,
            entries ?? [new RecommendationNavEntry(recommendation), new AboutNavEntry(about)]);
    }

    private sealed class StubNavEntry(int order, string label) : IFeatureNavEntry
    {
        public string RouteKey => "stub-" + order;

        public int Order => order;

        public int CreateCount { get; private set; }

        public NavItem CreateNavItem()
        {
            CreateCount++;
            return new NavItem { Label = label };
        }
    }
}
