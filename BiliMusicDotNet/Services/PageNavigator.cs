using System;
using System.Collections.Generic;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="IPageNavigator"/> 的默认实现：栈式覆盖页导航。</summary>
public sealed class PageNavigator : IPageNavigator
{
    private readonly List<ViewModelBase> _stack = [];

    /// <inheritdoc />
    public ViewModelBase? Current => _stack.Count == 0 ? null : _stack[^1];

    /// <inheritdoc />
    public bool CanGoBack => _stack.Count > 0;

    /// <inheritdoc />
    public event EventHandler<PageNavigatedEventArgs>? Navigated;

    /// <inheritdoc />
    public void Push(ViewModelBase page)
    {
        ArgumentNullException.ThrowIfNull(page);

        // 同一页重复 Push 会让返回键退很多层，这里直接忽略。
        if (ReferenceEquals(Current, page))
        {
            return;
        }

        var previous = Current;
        _stack.Add(page);
        (page as IPageLifecycle)?.OnPushed();
        Navigated?.Invoke(this, new PageNavigatedEventArgs(page, previous));
    }

    /// <inheritdoc />
    public bool Pop()
    {
        if (_stack.Count == 0)
        {
            return false;
        }

        var popped = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        (popped as IPageLifecycle)?.OnPopped();
        Navigated?.Invoke(this, new PageNavigatedEventArgs(Current, popped));
        return true;
    }

    /// <inheritdoc />
    public void Reset()
    {
        if (_stack.Count == 0)
        {
            return;
        }

        var previous = Current;

        // 栈内每页逆序通知：先关栈顶，再关下面的。
        for (var i = _stack.Count - 1; i >= 0; i--)
        {
            (_stack[i] as IPageLifecycle)?.OnReset();
        }

        _stack.Clear();
        Navigated?.Invoke(this, new PageNavigatedEventArgs(null, previous));
    }
}
