using BiliMusicDotNet.Services;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 安卓返回键：有覆盖页关一层，没有交给系统。
/// </summary>
public sealed class PageStackBackHandlerTests
{
    [Fact]
    public void 有覆盖页时返回true并关一层()
    {
        var navigator = new PageNavigator();
        navigator.Push(new TestPage());
        var handler = new PageStackBackHandler(navigator);

        var handled = handler.TryHandle();

        Assert.True(handled);
        Assert.Null(navigator.Current);
    }

    [Fact]
    public void 没有覆盖页时返回false()
    {
        var navigator = new PageNavigator();
        var handler = new PageStackBackHandler(navigator);

        var handled = handler.TryHandle();

        Assert.False(handled);
    }

    [Fact]
    public void Order为100()
    {
        var handler = new PageStackBackHandler(new PageNavigator());

        Assert.Equal(100, handler.Order);
    }

    private sealed class TestPage : ViewModelBase;
}
