using System;
using System.Threading.Tasks;

namespace BiliMusicDotNet.Abstracts;

/// <summary>界面线程转投：Post 不等待，InvokeAsync 把异常原样抛回调用方。</summary>
public interface IUiDispatcher
{
    /// <summary>把动作排到界面线程，不等待执行结果。</summary>
    void Post(Action action);

    /// <summary>在界面线程执行并等待完成。</summary>
    Task InvokeAsync(Func<Task> action);
}
