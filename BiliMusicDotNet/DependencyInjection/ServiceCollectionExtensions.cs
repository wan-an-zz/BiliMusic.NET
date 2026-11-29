using System;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Controls.Toast;
using BiliMusicDotNet.Logging;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Services.Settings;
using BiliMusicDotNet.ViewModels;
using BiliMusicDotNet.ViewModels.Navigation;
using BiliMusicDotNet.Views;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.DependencyInjection;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 共享注册：日志、视图模型、共享视图与视图定位器。
    /// 平台主界面（<see cref="Abstracts.IMainViewService"/>）由各平台 head 自行注册。
    /// </summary>
    public static IServiceCollection AddBiliMusicDotNet(this IServiceCollection services)
    {
        // 日志：ILogger<T> 经 NLog 输出，级别过滤由 nlog.config 统一决定。
        services.AddAppLogging();
        
        services.AddSingleton<ViewLocator>();

        // Messenger
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        // ViewModels
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<SettingViewModel>();
        services.AddSingleton<AboutPageViewModel>();
        services.AddSingleton<RecommendationPageViewModel>();

        // 功能入口：内置的推荐与关于，与功能模块注册的入口同一类型。
        services.AddSingleton<IFeatureNavEntry, RecommendationNavEntry>();
        services.AddSingleton<IFeatureNavEntry, AboutNavEntry>();

        // Views
        services.AddTransient<MainView>();
        services.AddTransient<MainWindow>();
        services.AddTransient<AboutPageView>();
        services.AddTransient<RecommendationPageView>();
        services.AddTransient<QrLoginView>();
        services.AddTransient<SettingView>();
        
        // Services
        // 凭据服务先注册：登录服务依赖它读取与落盘凭据。
        services.AddSingleton<ICredentialService, CredentialService>();
        services.AddSingleton<IBiliLoginService, BiliLoginService>();
        services.AddSingleton<ILoginStateService, LoginStateService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IMusicService, MusicService>();
        services.AddSingleton<IPlaybackClock, PlaybackClock>();
        services.AddSingleton<IWbiSigner, WbiSigner>();
        services.AddSingleton<IBiliApiClient, BiliApiClient>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPageNavigator, PageNavigator>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IBackHandler, PageStackBackHandler>();
        services.AddSingleton<ILocalStorage, LocalStorage>();
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton<ICoverImageService, CoverImageService>();
        services.AddSingleton<IFavoriteMembershipService, AlwaysFalseFavoriteMembershipService>();
        services.AddSingleton<IMusicDetailLauncher, NoopMusicDetailLauncher>();

        // 提示：桌面用 SukiUI 的 Toast，安卓用 CherylUI 自绘宿主。
#if ANDROID
        services.AddSingleton<CherylToastPresenter>();
        services.AddSingleton<CherylToastService>();
        services.AddSingleton<IToastService>(sp => sp.GetRequiredService<CherylToastService>());
#else
        services.AddSingleton<SukiToastService>();
        services.AddSingleton<IToastService>(sp => sp.GetRequiredService<SukiToastService>());
#endif

        // 四个功能模块各自注册；契约批次只提供空骨架。
        services.AddPlaybackUi();
        services.AddFavorites();
        services.AddSearch();
        services.AddLyrics();

        return services;
    }
}
