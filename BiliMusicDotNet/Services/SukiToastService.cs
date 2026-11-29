using Avalonia.Controls.Notifications;
using BiliMusicDotNet.Abstracts;
using SukiUI.Toasts;

namespace BiliMusicDotNet.Services;

/// <summary><see cref="IToastService"/> 的桌面实现：转投 UI 线程后交给 SukiUI 的 Toast 管理器。</summary>
public sealed class SukiToastService : IToastService
{
    private readonly IUiDispatcher _ui;

    /// <summary>由容器创建。</summary>
    public SukiToastService(IUiDispatcher ui)
        : this(ui, new SukiToastManager())
    {
    }

    /// <summary>完整构造：显式注入管理器，供测试替换。</summary>
    internal SukiToastService(IUiDispatcher ui, ISukiToastManager manager)
    {
        _ui = ui ?? throw new System.ArgumentNullException(nameof(ui));
        Manager = manager ?? throw new System.ArgumentNullException(nameof(manager));
    }

    /// <summary>Toast 管理器，供宿主 <c>SukiToastHost</c> 绑定。</summary>
    public ISukiToastManager Manager { get; }

    /// <inheritdoc />
    public void Show(string message, ToastKind kind = ToastKind.Info)
    {
        // 任意线程可调：先切 UI 线程，再碰 SukiUI 的对象。
        _ui.Post(() => ShowCore(message, kind));
    }

    /// <summary>提示类型到 SukiUI 通知类型的映射。</summary>
    internal static NotificationType TypeFor(ToastKind kind)
        => kind switch
        {
            ToastKind.Success => NotificationType.Success,
            ToastKind.Warning => NotificationType.Warning,
            ToastKind.Error => NotificationType.Error,
            _ => NotificationType.Information,
        };

    /// <summary>提示类型到标题的映射。</summary>
    internal static string TitleFor(ToastKind kind)
        => kind switch
        {
            ToastKind.Success => "完成",
            ToastKind.Warning => "注意",
            ToastKind.Error => "出错了",
            _ => "提示",
        };

    private void ShowCore(string message, ToastKind kind)
    {
        try
        {
            Manager.CreateSimpleInfoToast()
                .WithTitle(TitleFor(kind))
                .WithContent(message)
                .OfType(TypeFor(kind))
                .Queue();
        }
        catch
        {
            // 提示失败不该影响业务流程；这里吞掉，避免界面线程上的未处理异常。
        }
    }
}
