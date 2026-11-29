using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="IUiDispatcher"/> 的 Avalonia 实现：转投 <c>Dispatcher.UIThread</c>。</summary>
public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Dispatcher.UIThread.Post(action);
    }

    /// <inheritdoc />
    public Task InvokeAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Dispatcher.UIThread.InvokeAsync(action);
    }
}
