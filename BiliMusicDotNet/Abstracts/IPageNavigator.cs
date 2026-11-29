using System;
using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Abstracts;

/// <summary>覆盖页页面栈：压栈 / 出栈 / 清空，并发出导航通知。</summary>
public interface IPageNavigator
{
    /// <summary>栈顶页面；栈空时为 <see langword="null"/>。</summary>
    ViewModelBase? Current { get; }

    /// <summary>是否存在可返回的覆盖页。</summary>
    bool CanGoBack { get; }

    /// <summary>栈顶变化时触发。</summary>
    event EventHandler<PageNavigatedEventArgs>? Navigated;

    /// <summary>压入一个覆盖页；重复压入同一实例会被忽略。</summary>
    void Push(ViewModelBase page);

    /// <summary>弹出栈顶；空栈返回 <see langword="false"/>。</summary>
    bool Pop();

    /// <summary>清空页面栈。</summary>
    void Reset();
}
