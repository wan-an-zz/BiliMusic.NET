namespace BiliMusicDotNet.Abstracts;

/// <summary>覆盖页生命周期通知；页面按需实现，<c>PageNavigator</c> 只负责通知。</summary>
public interface IPageLifecycle
{
    /// <summary>页面被压入栈后调用。</summary>
    void OnPushed();

    /// <summary>页面被弹出栈后调用。</summary>
    void OnPopped();

    /// <summary>页面栈被清空时调用。</summary>
    void OnReset();
}
