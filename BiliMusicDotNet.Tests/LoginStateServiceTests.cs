using BiliMusicDotNet.Models.Login;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 登录态服务：登录态与 mid 随登录 / 登出变化，mid 取值顺序与事件透传。
/// </summary>
public sealed class LoginStateServiceTests
{
    [Fact]
    public void 未登录时IsLoggedIn为false且Mid为null()
    {
        var service = Create(out _);

        Assert.False(service.IsLoggedIn);
        Assert.Null(service.Mid);
    }

    [Fact]
    public void 登录成功后Mid从Profile取()
    {
        var login = new HeadlessServices.StubLoginService
        {
            IsLoggedIn = true,
            CurrentProfile = new BiliUserProfile(123, "用户", null, IsVip: false, Level: 0),
        };
        var service = new LoginStateService(login, new FakeCredentialStore());
        login.RaiseLoginSucceeded(login.CurrentProfile);

        Assert.True(service.IsLoggedIn);
        Assert.Equal(123, service.Mid);
    }

    [Fact]
    public async Task Profile为空时Mid从DedeUserId取()
    {
        var store = new FakeCredentialStore();
        await store.SaveAsync(new BiliLoginCredentials("sess", "jct", "456", "cookie"), TestContext.Current.CancellationToken);
        var login = new HeadlessServices.StubLoginService { IsLoggedIn = true, CurrentProfile = null };
        var service = new LoginStateService(login, store);

        Assert.True(service.IsLoggedIn);
        Assert.Equal(456, service.Mid);
    }

    [Fact]
    public void 登出后IsLoggedIn为false且Mid为null()
    {
        var login = new HeadlessServices.StubLoginService
        {
            IsLoggedIn = true,
            CurrentProfile = new BiliUserProfile(123, "用户", null, IsVip: false, Level: 0),
        };
        var service = new LoginStateService(login, new FakeCredentialStore());
        login.RaiseLoginSucceeded(login.CurrentProfile);

        login.IsLoggedIn = false;
        login.CurrentProfile = null;
        login.RaiseLoggedOut();

        Assert.False(service.IsLoggedIn);
        Assert.Null(service.Mid);
    }

    [Fact]
    public void 登录成功与登出透传StateChanged()
    {
        var login = new HeadlessServices.StubLoginService();
        var service = new LoginStateService(login, new FakeCredentialStore());
        var states = new List<LoginState>();
        service.StateChanged += (_, e) => states.Add(e.State);

        login.RaiseLoginSucceeded(null);
        login.RaiseLoggedOut();

        Assert.Equal([LoginState.LoggedIn, LoginState.Idle], states);
    }

    [Fact]
    public void 同一次变化不会因两个事件源重复透传()
    {
        var login = new HeadlessServices.StubLoginService();
        var service = new LoginStateService(login, new FakeCredentialStore());
        var states = new List<LoginState>();
        service.StateChanged += (_, e) => states.Add(e.State);

        login.RaiseLoginSucceeded(null);
        login.RaiseStateChanged(new LoginStateChangedEventArgs(LoginState.LoggedIn, "已登录", null));

        Assert.Equal([LoginState.LoggedIn], states);
    }

    private static LoginStateService Create(out HeadlessServices.StubLoginService login)
    {
        login = new HeadlessServices.StubLoginService();
        return new LoginStateService(login, new FakeCredentialStore());
    }
}
