using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 设置页的页面栈行为：压栈 / 出栈、IsOpen 跟随与关闭命令。
/// </summary>
public sealed class SettingPageTests
{
    [AvaloniaFact]
    public void Toggle压栈后再出栈()
    {
        var navigator = new PageNavigator();
        using var page = NewPage(navigator);

        page.ToggleCommand.Execute(null);

        Assert.True(page.IsOpen);
        Assert.Same(page, navigator.Current);

        page.ToggleCommand.Execute(null);

        Assert.False(page.IsOpen);
        Assert.Null(navigator.Current);
    }

    [AvaloniaFact]
    public void CloseCommand出栈()
    {
        var navigator = new PageNavigator();
        using var page = NewPage(navigator);
        page.ToggleCommand.Execute(null);

        page.CloseCommand.Execute(null);

        Assert.False(page.IsOpen);
        Assert.Null(navigator.Current);
    }

    [AvaloniaFact]
    public void 未打开时CloseCommand不报错也不出栈()
    {
        var navigator = new PageNavigator();
        using var page = NewPage(navigator);

        page.CloseCommand.Execute(null);

        Assert.False(page.IsOpen);
        Assert.Null(navigator.Current);
    }

    [AvaloniaFact]
    public void IsOpen跟随页面栈变化()
    {
        var navigator = new PageNavigator();
        using var page = NewPage(navigator);
        page.ToggleCommand.Execute(null);

        navigator.Pop();
        Assert.False(page.IsOpen);

        navigator.Push(page);
        Assert.True(page.IsOpen);
    }

    private static SettingViewModel NewPage(PageNavigator navigator)
        => new(new FakeSettingsService(), navigator);
}
