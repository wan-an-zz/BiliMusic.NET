using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>立即执行并记录调用次数，用来断言界面更新确实经过调度器。</summary>
internal sealed class RecordingUiDispatcher : IUiDispatcher
{
    /// <summary>InvokeAsync 的调用次数。</summary>
    public int InvokeCount { get; private set; }

    /// <summary>已排队的 Post 动作，由用例决定何时执行。</summary>
    public List<Action> Posted { get; } = [];

    /// <inheritdoc />
    public void Post(Action action) => Posted.Add(action);

    /// <inheritdoc />
    public Task InvokeAsync(Func<Task> action)
    {
        InvokeCount++;
        return action();
    }

    /// <summary>执行全部已排队的动作。</summary>
    public void RunAll()
    {
        foreach (var action in Posted.ToArray())
        {
            action();
        }

        Posted.Clear();
    }
}
