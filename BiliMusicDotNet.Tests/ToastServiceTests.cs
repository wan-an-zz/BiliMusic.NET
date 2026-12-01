using System;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using SukiUI.Toasts;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// Toast 服务：类型映射、文案透传、线程转投与异常隔离。
/// </summary>
public sealed class ToastServiceTests
{
    [Theory]
    [InlineData(ToastKind.Info, NotificationType.Information)]
    [InlineData(ToastKind.Success, NotificationType.Success)]
    [InlineData(ToastKind.Warning, NotificationType.Warning)]
    [InlineData(ToastKind.Error, NotificationType.Error)]
    public void 四种提示类型映射到正确的通知类型(ToastKind kind, NotificationType expected)
        => Assert.Equal(expected, SukiToastService.TypeFor(kind));

    [Theory]
    [InlineData(ToastKind.Info, "提示")]
    [InlineData(ToastKind.Success, "完成")]
    [InlineData(ToastKind.Warning, "注意")]
    [InlineData(ToastKind.Error, "出错了")]
    public void 四种提示类型映射到正确标题(ToastKind kind, string expected)
        => Assert.Equal(expected, SukiToastService.TitleFor(kind));

    [AvaloniaTheory]
    [InlineData(ToastKind.Info, "提示")]
    [InlineData(ToastKind.Success, "完成")]
    [InlineData(ToastKind.Warning, "注意")]
    [InlineData(ToastKind.Error, "出错了")]
    public void 每种提示类型都真的入队(ToastKind kind, string expectedTitle)
    {
        var ui = new FakeUiDispatcher();
        var service = new SukiToastService(ui);
        ISukiToast? queued = null;
        service.Manager.OnToastQueued += (_, e) => queued = e.Toast;

        service.Show("内容", kind);
        ui.RunAll();

        Assert.NotNull(queued);
        Assert.Equal(expectedTitle, queued!.Title);
        Assert.Equal("内容", queued.Content);
    }

    [AvaloniaFact]
    public void Show经Post转投UI线程并透传文案()
    {
        var ui = new FakeUiDispatcher();
        var service = new SukiToastService(ui);
        ISukiToast? queued = null;
        service.Manager.OnToastQueued += (_, e) => queued = e.Toast;

        service.Show("已加入下一首", ToastKind.Success);

        Assert.Single(ui.Posted);
        Assert.Null(queued);

        ui.RunAll();

        Assert.NotNull(queued);
        Assert.Equal("已加入下一首", queued!.Content);
        Assert.Equal("完成", queued.Title);
    }

    [AvaloniaFact]
    public void 安卓Toast也经Post转投()
    {
        var ui = new FakeUiDispatcher();
        var service = new CherylToastService(ui);

        service.Show("你好", ToastKind.Info);

        // 未绑定宿主时只排队不执行；执行排队动作也不应抛异常。
        Assert.Single(ui.Posted);
        Assert.Null(Record.Exception(ui.RunAll));
    }

    [AvaloniaFact]
    public void Manager异常不冒泡到业务()
    {
        var ui = new FakeUiDispatcher();
        var service = new SukiToastService(ui, new ThrowingToastManager());
        service.Show("x", ToastKind.Error);

        var exception = Record.Exception(ui.RunAll);

        Assert.Null(exception);
    }

    private sealed class ThrowingToastManager : ISukiToastManager
    {
#pragma warning disable CS0067
        public event SukiToastQueuedEventHandler? OnToastQueued;
        public event SukiToastDismissedEventHandler? OnToastDismissed;
        public event EventHandler? OnAllToastsDismissed;
#pragma warning restore CS0067

        public void Queue(ISukiToast toast) => throw new InvalidOperationException("boom");

        public void Dismiss(ISukiToast toast, SukiToastDismissSource source)
        {
        }

        public void Dismiss(int index, SukiToastDismissSource source)
        {
        }

        public void DismissRange(int index, int count)
        {
        }

        public void EnsureMaximum(int maximum)
        {
        }

        public void DismissAll()
        {
        }

        public bool IsDismissed(ISukiToast toast) => true;

        public void SetDismissTimerPollingInterval(int interval)
        {
        }

        public void SetDismissTimerPollingInterval(TimeSpan interval)
        {
        }
    }
}
