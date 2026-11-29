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
#pragma warning disable CA1422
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
#pragma warning restore CA1422

    /// <summary>退出时先释放播放服务，再释放容器，让单例的 Dispose/Flush 执行。</summary>
    protected override void OnDestroy()
    {
        BiliMusicDotNet.App.Services?.GetService<IMusicService>()?.Dispose();
        (BiliMusicDotNet.App.Services as IDisposable)?.Dispose();
        base.OnDestroy();
    }
}
