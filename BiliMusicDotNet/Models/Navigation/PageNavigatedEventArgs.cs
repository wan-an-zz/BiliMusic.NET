using System;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Models.Navigation;

/// <summary>页面栈变化的事件参数。</summary>
/// <param name="current">变化后的栈顶页面；栈空时为 <see langword="null"/>。</param>
/// <param name="previous">变化前的栈顶页面；首次压栈时为 <see langword="null"/>。</param>
public sealed class PageNavigatedEventArgs(ViewModelBase? current, ViewModelBase? previous) : EventArgs
{
    /// <summary>变化后的栈顶页面。</summary>
    public ViewModelBase? Current { get; } = current;

    /// <summary>变化前的栈顶页面。</summary>
    public ViewModelBase? Previous { get; } = previous;

    /// <summary>是否存在可返回的覆盖页。</summary>
    public bool CanGoBack => Current is not null;
}
