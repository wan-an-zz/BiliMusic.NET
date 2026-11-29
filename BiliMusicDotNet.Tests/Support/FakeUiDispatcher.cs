using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>记录 Post 的动作，由用例决定何时执行；InvokeAsync 同步执行。</summary>
internal sealed class FakeUiDispatcher : IUiDispatcher
{
    /// <summary>尚未执行的动作。</summary>
    public List<Action> Posted { get; } = [];

    /// <inheritdoc />
    public void Post(Action action) => Posted.Add(action);

    /// <inheritdoc />
    public Task InvokeAsync(Func<Task> action) => action();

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
