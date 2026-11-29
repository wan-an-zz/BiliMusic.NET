using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Controls.Toast;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="IToastService"/> 的安卓实现：转投 UI 线程后交给自绘的 CherylUI 宿主。</summary>
public sealed class CherylToastService : IToastService
{
    private readonly IUiDispatcher _ui;
    private CherylToastPresenter? _presenter;

    /// <summary>由容器创建。</summary>
    public CherylToastService(IUiDispatcher ui)
    {
        _ui = ui;
    }

    /// <summary>绑定当前主视图里的宿主；Activity 重建时由新视图重新绑定。</summary>
    public void Attach(CherylToastPresenter presenter) => _presenter = presenter;

    /// <inheritdoc />
    public void Show(string message, ToastKind kind = ToastKind.Info)
    {
        // 任意线程可调：先切 UI 线程，再碰宿主控件。
        _ui.Post(() => _presenter?.Show(message, kind));
    }
}
