using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels;
using BiliMusicDotNet.ViewModels.Navigation;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 主视图模型的覆盖页状态：打开 / 关闭都不改选中项，点导航项与关闭命令等价。
/// </summary>
public sealed class PageOverlayTests
{
    [AvaloniaFact]
    public void 打开设置后选中项不变且覆盖层打开()
    {
        var main = NewMain(out _, out var settings, out _);
        var first = main.AllViews[0];
        main.SelectedNavItem = first;

        settings.ToggleCommand.Execute(null);

        Assert.True(main.IsOverlayOpen);
        Assert.Same(settings, main.OverlayContent);
        Assert.Same(first, main.SelectedNavItem);
    }

    [AvaloniaFact]
    public void 关闭设置后覆盖层清空且选中项不变()
    {
        var main = NewMain(out _, out var settings, out _);
        var first = main.AllViews[0];
        main.SelectedNavItem = first;
        settings.ToggleCommand.Execute(null);

        settings.ToggleCommand.Execute(null);

        Assert.False(main.IsOverlayOpen);
        Assert.Null(main.OverlayContent);
        Assert.Same(first, main.SelectedNavItem);
    }

    [AvaloniaFact]
    public void 覆盖页打开时点导航项会清空覆盖页()
    {
        var main = NewMain(out _, out var settings, out _);
        main.SelectedNavItem = main.AllViews[0];
        settings.ToggleCommand.Execute(null);
        var target = main.AllViews[1];

        main.SelectedNavItem = target;

        Assert.False(main.IsOverlayOpen);
        Assert.Null(main.OverlayContent);
        Assert.Same(target, main.SelectedNavItem);
    }

    [AvaloniaFact]
    public void CloseOverlayCommand关闭覆盖页且选中项不变()
    {
        var main = NewMain(out _, out var settings, out _);
        var first = main.AllViews[0];
        main.SelectedNavItem = first;
        settings.ToggleCommand.Execute(null);

        main.CloseOverlayCommand.Execute(null);

        Assert.False(main.IsOverlayOpen);
        Assert.Null(main.OverlayContent);
        Assert.Same(first, main.SelectedNavItem);
    }

    [AvaloniaFact]
    public void 同项再点击经策略与关闭命令关掉覆盖页()
    {
        var main = NewMain(out _, out var settings, out _);
        var first = main.AllViews[0];
        main.SelectedNavItem = first;
        settings.ToggleCommand.Execute(null);

        // 导航控件在同项点击时先问策略，再执行外壳绑定的关闭命令。
        Assert.True(NavSelectionPolicy.ShouldRaiseRepeated(main.SelectedNavItem, first));
        main.CloseOverlayCommand.Execute(null);

        Assert.False(main.IsOverlayOpen);
        Assert.Same(first, main.SelectedNavItem);
    }

    [AvaloniaFact]
    public void 导航服务跳转会清空覆盖页并切换选中项()
    {
        var main = NewMain(out _, out var settings, out var navigation);
        main.SelectedNavItem = main.AllViews[0];
        settings.ToggleCommand.Execute(null);
        var target = main.AllViews[1];
        navigation.Register("target", target);

        navigation.NavigateTo("target");

        Assert.False(main.IsOverlayOpen);
        Assert.Null(main.OverlayContent);
        Assert.Same(target, main.SelectedNavItem);
    }

    private static MainViewModel NewMain(
        out PageNavigator navigator,
        out SettingViewModel settings,
        out NavigationService navigation)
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
            [
                new RecommendationNavEntry(recommendation),
                new AboutNavEntry(about),
            ]);
    }
}
