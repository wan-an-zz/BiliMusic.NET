using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Services;

/// <summary>安卓返回键：有覆盖页就关一层，没有则交给系统。</summary>
public sealed class PageStackBackHandler(IPageNavigator navigator) : IBackHandler
{
    /// <inheritdoc />
    public int Order => 100;

    /// <inheritdoc />
    public bool TryHandle() => navigator.Pop();
}
