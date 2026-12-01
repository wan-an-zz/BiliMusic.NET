namespace BiliMusicDotNet.Models.Layout;

/// <summary>界面布局常量；尺寸集中在这里，改版式时只动这个文件。</summary>
public static class LayoutMetrics
{
    /// <summary>桌面控制岛高度。</summary>
    public const double DesktopIslandHeight = 88;

    /// <summary>安卓控制岛高度。</summary>
    public const double AndroidIslandHeight = 76;

    /// <summary>控制岛与内容底部的间隙。</summary>
    public const double IslandGap = 8;

    /// <summary>桌面端覆盖页底部留白，避免被常驻控制岛遮住。</summary>
    public const double OverlayBottomInset = DesktopIslandHeight + IslandGap;

    /// <summary>安卓端覆盖页底部留白，按安卓控制岛高度计算。</summary>
    public const double AndroidOverlayBottomInset = AndroidIslandHeight + IslandGap;
}
