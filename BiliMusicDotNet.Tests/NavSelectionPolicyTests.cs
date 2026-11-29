using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 同项再点击判定：两个导航控件据此决定"关闭覆盖页"还是走正常选中。
/// </summary>
public sealed class NavSelectionPolicyTests
{
    [Fact]
    public void 同一项再点击返回true()
    {
        var item = new NavItem { Label = "推荐" };

        Assert.True(NavSelectionPolicy.ShouldRaiseRepeated(item, item));
    }

    [Fact]
    public void 不同项返回false()
    {
        var first = new NavItem { Label = "A" };
        var second = new NavItem { Label = "B" };

        Assert.False(NavSelectionPolicy.ShouldRaiseRepeated(first, second));
    }

    [Fact]
    public void 任一为空返回false()
    {
        var item = new NavItem { Label = "A" };

        Assert.False(NavSelectionPolicy.ShouldRaiseRepeated(null, item));
        Assert.False(NavSelectionPolicy.ShouldRaiseRepeated(item, null));
        Assert.False(NavSelectionPolicy.ShouldRaiseRepeated(null, null));
    }
}
