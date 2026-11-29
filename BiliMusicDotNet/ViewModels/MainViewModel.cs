using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly ILogger<MainViewModel> _logger;
    private readonly IBiliLoginService _loginService;
    private readonly IPageNavigator _pageNavigator;
    private readonly INavigationService _navigation;

    public ObservableCollection<NavItem> AllViews { get; } = [];

    /// <summary>当前导航项；由导航控件双向绑定。</summary>
    [ObservableProperty]
    private NavItem? _selectedNavItem;

    /// <summary>覆盖层当前显示的页面；由页面栈通知维护。</summary>
    [ObservableProperty]
    private ViewModelBase? _overlayContent;

    /// <summary>覆盖层是否打开；由页面栈通知维护。</summary>
    [ObservableProperty]
    private bool _isOverlayOpen;

    /// <summary>
    /// 由容器创建：日志器、登录服务、页面栈、导航服务与功能入口都由依赖注入提供。
    /// </summary>
    public MainViewModel(
        ILogger<MainViewModel> logger,
        IBiliLoginService loginService,
        IPageNavigator pageNavigator,
        INavigationService navigation,
        IEnumerable<IFeatureNavEntry> navEntries)
    {
        _logger = logger;
        _loginService = loginService;
        _pageNavigator = pageNavigator;
        _navigation = navigation;

        _pageNavigator.Navigated += OnPageNavigated;
        _navigation.Requested += OnNavigationRequested;

        foreach (var entry in navEntries.OrderBy(entry => entry.Order))
        {
            var item = entry.CreateNavItem();
            AllViews.Add(item);
            _navigation.Register(entry.RouteKey, item);
        }

        _ = RestoreSessionAsync();

        _logger.LogInformation("主视图模型已创建");
    }

    /// <summary>关闭覆盖层；导航控件"同项再点击"绑这个命令。</summary>
    [RelayCommand]
    private void CloseOverlay() => _pageNavigator.Reset();

    partial void OnSelectedNavItemChanged(NavItem? value)
    {
        // 用户点了导航项：覆盖页一律让位。
        if (value is not null)
        {
            _pageNavigator.Reset();
        }
    }

    private void OnPageNavigated(object? sender, PageNavigatedEventArgs e)
    {
        OverlayContent = e.Current;
        IsOverlayOpen = e.Current is not null;
    }

    private void OnNavigationRequested(object? sender, NavItem item)
    {
        _pageNavigator.Reset();
        SelectedNavItem = item;
    }

    /// <summary>
    /// 启动时恢复上次的登录态
    /// </summary>
    /// <remarks>
    /// 构造函数不能 await，这里只能 fire-and-forget，所以异常必须自己吞掉——未观测的异常不会有人处理。
    /// 恢复成功时由 <see cref="AboutPageViewModel"/> 订阅的 LoginSucceeded 换头像与用户名。
    /// </remarks>
    private async Task RestoreSessionAsync()
    {
        try
        {
            if (!await _loginService.TryRestoreSessionAsync().ConfigureAwait(true))
            {
                _logger.LogInformation("没有可恢复的登录态");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "恢复登录态失败，本次按未登录启动");
        }
    }
}
