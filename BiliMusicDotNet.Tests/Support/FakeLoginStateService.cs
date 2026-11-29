using System;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Login;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>可配置的 <see cref="ILoginStateService"/>：登录态与 mid 直接赋值，可手动触发事件。</summary>
internal sealed class FakeLoginStateService : ILoginStateService
{
    public bool IsLoggedIn { get; set; }

    public long? Mid { get; set; }

    public event EventHandler<LoginStateChangedEventArgs>? StateChanged;

    public void RaiseStateChanged()
        => StateChanged?.Invoke(
            this,
            new LoginStateChangedEventArgs(IsLoggedIn ? LoginState.LoggedIn : LoginState.Idle, string.Empty, null));
}
