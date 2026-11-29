using Avalonia.Controls;
using BiliMusicDotNet.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.Controls;

/// <summary>桌面 Toast 宿主：把 SukiUI 的 Toast 管理器接到界面最上层。</summary>
public partial class ToastHost : UserControl
{
    public ToastHost()
    {
        InitializeComponent();

        if (App.Services?.GetService<SukiToastService>() is { } toast)
        {
            Host.Manager = toast.Manager;
        }
    }
}
