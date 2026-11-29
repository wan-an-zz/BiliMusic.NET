namespace BiliMusicDotNet.Abstracts;

/// <summary>提示的语义类型。</summary>
public enum ToastKind
{
    /// <summary>普通提示。</summary>
    Info,

    /// <summary>操作成功。</summary>
    Success,

    /// <summary>需要注意。</summary>
    Warning,

    /// <summary>出错了。</summary>
    Error,
}

/// <summary>统一提示入口；业务只依赖本接口，不碰具体 UI 库。</summary>
public interface IToastService
{
    /// <summary>弹一条提示；任何线程可调，实现内部会转投界面线程。</summary>
    /// <param name="message">提示文案。</param>
    /// <param name="kind">提示类型。</param>
    void Show(string message, ToastKind kind = ToastKind.Info);
}
