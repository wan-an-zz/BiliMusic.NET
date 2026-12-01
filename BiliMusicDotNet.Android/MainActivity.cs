using System;
using System.Linq;
using Android.App;
using Android.Content.PM;
using Avalonia;
using Avalonia.Android;
using BiliMusicDotNet.Abstracts;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.Android;

[Activity(
    Label = "BiliMusicDotNet.Android",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@drawable/icon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
    /// <summary>返回键先交给注册的处理器链，没人处理才交给系统。</summary>
// 覆写 OnBackPressed 才拿得到返回键：CA1422 是"该 API 在新系统已过时"，CA1416 是"最低版本低于 24"，
// 两者都只影响这一处调用，统一在这里关掉。
#pragma warning disable CA1416, CA1422
    public override void OnBackPressed()
    {
        var services = BiliMusicDotNet.App.Services;
        if (services is not null)
        {
            foreach (var handler in services.GetServices<IBackHandler>().OrderBy(handler => handler.Order))
            {
                if (handler.TryHandle())
                {
                    return;
                }
            }
        }

        base.OnBackPressed();
    }
#pragma warning restore CA1416, CA1422

    /// <summary>退出时先释放播放服务，再释放容器，让单例的 Dispose/Flush 执行。</summary>
    protected override void OnDestroy()
    {
        var services = BiliMusicDotNet.App.Services;
        if (services is not null)
        {
            services.GetService<IMusicService>()?.Dispose();
            (services as IDisposable)?.Dispose();

            // 容器已释放：置空后 Activity 重建时由 CustomizeAppBuilder 重新构建，避免复用已释放的 provider。
            BiliMusicDotNet.App.Services = null;
        }

        base.OnDestroy();
    }
}
