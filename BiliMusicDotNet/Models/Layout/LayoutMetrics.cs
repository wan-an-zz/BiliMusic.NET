namespace BiliMusicDotNet.Models.Layout;

/// <summary>界面布局常量：所有尺寸只在这里定义，页面与外壳不得写死数字。</summary>
public static class LayoutMetrics
{
    /// <summary>桌面控制岛高度。</summary>
    public const double DesktopIslandHeight = 88;

    /// <summary>安卓控制岛高度。</summary>
    public const double AndroidIslandHeight = 76;

    /// <summary>控制岛与内容底部的间隙。</summary>
    public const double IslandGap = 8;

    /// <summary>覆盖页底部留白，避免被常驻控制岛遮住。</summary>
    public const double OverlayBottomInset = DesktopIslandHeight + IslandGap;
}
