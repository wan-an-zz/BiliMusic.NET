using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.Services;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 导航服务：注册、跳转与未注册报错。
/// </summary>
public sealed class NavigationServiceTests
{
    [Fact]
    public void 注册后能跳转并携带目标项()
    {
        var service = new NavigationService();
        var item = new NavItem { Label = "关于" };
        NavItem? received = null;
        service.Requested += (_, target) => received = target;

        service.Register("about", item);
        service.NavigateTo("about");

        Assert.Same(item, received);
    }

    [Fact]
    public void 未注册路由抛出异常()
    {
        var service = new NavigationService();

        var ex = Assert.Throws<InvalidOperationException>(() => service.NavigateTo("missing"));

        Assert.Contains("missing", ex.Message);
    }

    [Fact]
    public void 重复注册覆盖旧项()
    {
        var service = new NavigationService();
        var first = new NavItem { Label = "第一" };
        var second = new NavItem { Label = "第二" };
        service.Register("route", first);
        service.Register("route", second);
        NavItem? received = null;
        service.Requested += (_, target) => received = target;

        service.NavigateTo("route");

        Assert.Same(second, received);
    }
}
