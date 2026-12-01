using System;
using BiliMusicDotNet.Models.Login;

namespace BiliMusicDotNet.Abstracts;

/// <summary>业务层判断登录态与取 mid 的入口。</summary>
/// <remarks>
/// 登录态有两个来源（登录服务与凭据文件），由本接口合并；业务层直读它们会拿到不一致的结果。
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
