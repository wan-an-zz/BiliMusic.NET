using Avalonia;
using Avalonia.Controls;
using BiliMusicDotNet.Models.Layout;

namespace BiliMusicDotNet.Views;

public partial class SettingView : UserControl
{
    public SettingView()
    {
        InitializeComponent();

        // 覆盖页底部给常驻控制岛留白：尺寸只从 LayoutMetrics 取，不写死像素。
        if (this.FindControl<Grid>("DesktopContentGrid") is { } desktop)
        {
            desktop.Margin = new Thickness(24, 56, 24, LayoutMetrics.OverlayBottomInset);
        }

#if ANDROID
        const double bottomInset = LayoutMetrics.AndroidOverlayBottomInset;
#else
        const double bottomInset = LayoutMetrics.OverlayBottomInset;
#endif
        if (this.FindControl<StackPanel>("AndroidContentPanel") is { } android)
        {
            android.Margin = new Thickness(0, 20, 0, bottomInset);
        }
    }
}
