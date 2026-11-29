using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 页面栈：压栈 / 出栈 / 清空、事件参数与生命周期通知。
/// </summary>
public sealed class PageNavigatorTests
{
    [Fact]
    public void 空栈时Current为null且CanGoBack为false()
    {
        var navigator = new PageNavigator();

        Assert.Null(navigator.Current);
        Assert.False(navigator.CanGoBack);
    }

    [Fact]
    public void Push两次后Current是第二个且CanGoBack为true()
    {
        var navigator = new PageNavigator();
        var first = new TestPage();
        var second = new TestPage();

        navigator.Push(first);
        navigator.Push(second);

        Assert.Same(second, navigator.Current);
        Assert.True(navigator.CanGoBack);
    }

    [Fact]
    public void 重复Push同一实例不叠加且事件只发一次()
    {
        var navigator = new PageNavigator();
        var page = new TestPage();
        var raised = 0;
        navigator.Navigated += (_, _) => raised++;

        navigator.Push(page);
        navigator.Push(page);

        Assert.Equal(1, raised);
        Assert.True(navigator.CanGoBack);
    }

    [Fact]
    public void Pop返回true并回到上一页()
    {
        var navigator = new PageNavigator();
        var first = new TestPage();
        var second = new TestPage();
        navigator.Push(first);
        navigator.Push(second);

        var ok = navigator.Pop();

        Assert.True(ok);
        Assert.Same(first, navigator.Current);
    }

    [Fact]
    public void 空栈Pop返回false且不发事件()
    {
        var navigator = new PageNavigator();
        var raised = 0;
        navigator.Navigated += (_, _) => raised++;

        var ok = navigator.Pop();

        Assert.False(ok);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void Reset清空栈并发出null事件()
    {
        var navigator = new PageNavigator();
        navigator.Push(new TestPage());
        PageNavigatedEventArgs? args = null;
        navigator.Navigated += (_, e) => args = e;

        navigator.Reset();

        Assert.Null(navigator.Current);
        Assert.False(navigator.CanGoBack);
        Assert.NotNull(args);
        Assert.Null(args!.Current);
    }

    [Fact]
    public void 事件参数携带当前页与上一页()
    {
        var navigator = new PageNavigator();
        var first = new TestPage();
        var second = new TestPage();
        PageNavigatedEventArgs? args = null;
        navigator.Navigated += (_, e) => args = e;

        navigator.Push(first);
        navigator.Push(second);

        Assert.Same(second, args!.Current);
        Assert.Same(first, args.Previous);
        Assert.True(args.CanGoBack);
    }

    [Fact]
    public void 生命周期通知按顺序触发()
    {
        var navigator = new PageNavigator();
        var first = new TestPage();
        var second = new TestPage();

        navigator.Push(first);
        navigator.Push(second);
        Assert.Equal(["Pushed"], first.Events);
        Assert.Equal(["Pushed"], second.Events);

        navigator.Pop();
        Assert.Equal(["Pushed", "Popped"], second.Events);
        Assert.Equal(["Pushed"], first.Events);
    }

    [Fact]
    public void Reset逆序通知栈内每页()
    {
        var navigator = new PageNavigator();
        var first = new TestPage();
        var second = new TestPage();
        navigator.Push(first);
        navigator.Push(second);

        navigator.Reset();

        Assert.Equal(["Pushed", "Reset"], first.Events);
        Assert.Equal(["Pushed", "Reset"], second.Events);
    }

    [Fact]
    public void 页面未实现生命周期时跳过且不抛()
    {
        var navigator = new PageNavigator();
        var plain = new PlainPage();
        navigator.Push(plain);

        var ok = navigator.Pop();

        Assert.True(ok);
        Assert.Null(navigator.Current);
    }

    private sealed class TestPage : ViewModelBase, IPageLifecycle
    {
        public List<string> Events { get; } = [];

        public void OnPushed() => Events.Add("Pushed");

        public void OnPopped() => Events.Add("Popped");

        public void OnReset() => Events.Add("Reset");
    }

    private sealed class PlainPage : ViewModelBase;
}
