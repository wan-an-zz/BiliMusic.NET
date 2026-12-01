using System;
using System.Globalization;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Login;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="ILoginStateService"/> 的默认实现：订阅登录服务，向业务层暴露登录态与 mid。
/// </summary>
public sealed class LoginStateService : ILoginStateService
{
    private readonly IBiliLoginService _login;
    private readonly ICredentialService _credential;
    private (LoginState State, string Message)? _lastForwarded;

    /// <summary>由容器创建。</summary>
    public LoginStateService(IBiliLoginService login, ICredentialService credential)
    {
        _login = login ?? throw new ArgumentNullException(nameof(login));
        _credential = credential ?? throw new ArgumentNullException(nameof(credential));

        _login.LoginSucceeded += OnLoginSucceeded;
        _login.LoggedOut += OnLoggedOut;
        _login.StateChanged += OnStateChanged;
    }

    /// <inheritdoc />
    public bool IsLoggedIn => _login.IsLoggedIn;

    /// <inheritdoc />
    public long? Mid
    {
        get
        {
            if (_login.CurrentProfile is { } profile)
            {
                return profile.Mid;
            }

            var dedeUserId = _credential.Current?.DedeUserId;
            return long.TryParse(dedeUserId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mid)
                ? mid
                : null;
        }
    }

    /// <inheritdoc />
    public event EventHandler<LoginStateChangedEventArgs>? StateChanged;

    private void OnLoginSucceeded(object? sender, LoginSucceededEventArgs e)
        => Forward(new LoginStateChangedEventArgs(LoginState.LoggedIn, "已登录", e.Profile));

    private void OnLoggedOut(object? sender, LoggedOutEventArgs e)
        => Forward(new LoginStateChangedEventArgs(LoginState.Idle, "已登出", null));

    private void OnStateChanged(object? sender, LoginStateChangedEventArgs e) => Forward(e);

    /// <summary>登录服务对同一次状态变化会同时发专用事件与 StateChanged，这里只放行一次。</summary>
    private void Forward(LoginStateChangedEventArgs args)
    {
        if (_lastForwarded == (args.State, args.Message))
        {
            return;
        }

        _lastForwarded = (args.State, args.Message);
        StateChanged?.Invoke(this, args);
    }
}
