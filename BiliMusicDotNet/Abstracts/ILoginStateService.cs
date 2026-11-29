using System;
using BiliMusicDotNet.Models.Login;

namespace BiliMusicDotNet.Abstracts;

/// <summary>业务层判断登录态与取 mid 的唯一入口。</summary>
/// <remarks>
/// 收藏夹、歌词、搜索等业务层只通过本接口判断登录态与取 mid，
/// 不得直读 <see cref="ICredentialService"/> 或 <see cref="IBiliLoginService"/>。
/// </remarks>
public interface ILoginStateService
{
    /// <summary>是否已登录。</summary>
    bool IsLoggedIn { get; }

    /// <summary>当前用户 mid；未登录或取不到时为 <see langword="null"/>。</summary>
    long? Mid { get; }

    /// <summary>登录态变化时触发。</summary>
    event EventHandler<LoginStateChangedEventArgs>? StateChanged;
}
