using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Models.Navigation;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 图标资源：契约补齐的每个资源键都能从 <c>Styles/Icons.axaml</c> 取到几何。
/// </summary>
public sealed class IconResourceTests
{
    private static readonly string[] Keys =
    [
        NavIcon.Favorite,
        NavIcon.Play,
        NavIcon.Pause,
        NavIcon.Previous,
        NavIcon.Next,
        NavIcon.Queue,
        NavIcon.Expand,
        NavIcon.Shuffle,
        NavIcon.Repeat,
        NavIcon.RepeatOne,
        NavIcon.Volume,
        NavIcon.Lyrics,
        NavIcon.Add,
        NavIcon.Delete,
        NavIcon.Refresh,
    ];

    [AvaloniaFact]
    public void 新增图标都能取到Geometry()
    {
        foreach (var key in Keys)
        {
            Assert.True(NavIcon.Resolve(key) is not null, $"图标 {key} 取不到 Geometry");
        }
    }
}
