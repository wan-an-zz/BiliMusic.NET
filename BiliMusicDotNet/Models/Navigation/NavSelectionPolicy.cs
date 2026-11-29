namespace BiliMusicDotNet.Models.Navigation;

/// <summary>导航项点击的判定策略：点的是不是当前已选中的那一项。</summary>
/// <remarks>
/// 抽成核心纯函数是为了让 Headless 测试能直接断言；导航控件内部的真实点击分派仍需人工验收。
/// </remarks>
public static class NavSelectionPolicy
{
    /// <summary>判断是否属于"同项再点击"。</summary>
    /// <param name="current">当前选中项。</param>
    /// <param name="clicked">被点击的项。</param>
    /// <returns>点击的是同一个实例时为 <see langword="true"/>。</returns>
    public static bool ShouldRaiseRepeated(object? current, object? clicked)
        => clicked is not null && ReferenceEquals(current, clicked);
}
