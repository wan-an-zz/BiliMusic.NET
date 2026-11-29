using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using BiliMusicDotNet.Services;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 界面线程转投：Post 与 InvokeAsync 都落到 UI 线程，InvokeAsync 把异常抛回调用方。
/// </summary>
public sealed class UiDispatcherTests
{
    [AvaloniaFact]
    public async Task Post在UI线程执行()
    {
        var dispatcher = new AvaloniaUiDispatcher();
        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        dispatcher.Post(() => completed.SetResult(Dispatcher.UIThread.CheckAccess()));

        var ranOnUiThread = await completed.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);
        Assert.True(ranOnUiThread);
    }

    [AvaloniaFact]
    public async Task InvokeAsync在UI线程执行()
    {
        var dispatcher = new AvaloniaUiDispatcher();
        var ranOnUiThread = false;

        await dispatcher.InvokeAsync(() =>
        {
            ranOnUiThread = Dispatcher.UIThread.CheckAccess();
            return Task.CompletedTask;
        });

        Assert.True(ranOnUiThread);
    }

    [AvaloniaFact]
    public async Task InvokeAsync把异常抛回调用方()
    {
        var dispatcher = new AvaloniaUiDispatcher();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.InvokeAsync(() => Task.FromException(new InvalidOperationException("boom"))));
    }
}
