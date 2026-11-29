namespace BiliMusicDotNet.Abstracts;

/// <summary>安卓返回键处理器；<see cref="Order"/> 小的先处理。</summary>
public interface IBackHandler
{
    /// <summary>处理顺序，升序。</summary>
    int Order { get; }

    /// <summary>尝试处理一次返回；已处理返回 <see langword="true"/>。</summary>
    bool TryHandle();
}
