using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 覆盖页底色：两个主题变体都必须存在且完全不透明，否则底层页面会透上来。
/// </summary>
public sealed class OverlaySurfaceTests
{
    [AvaloniaFact]
    public void 浅色与深色主题都有不透明的覆盖页底色()
    {
        var app = Application.Current!;

        AssertOpaque(app, ThemeVariant.Light);
        AssertOpaque(app, ThemeVariant.Dark);
    }

    private static void AssertOpaque(Application app, ThemeVariant variant)
    {
        Assert.True(
            app.TryFindResource("OverlaySurfaceBrush", variant, out var resource),
            $"主题 {variant} 下找不到 OverlaySurfaceBrush");
        var brush = Assert.IsType<SolidColorBrush>(resource);
        Assert.Equal((byte)255, brush.Color.A);
    }
}
