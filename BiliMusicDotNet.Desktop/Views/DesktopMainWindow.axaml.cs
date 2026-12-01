using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.Desktop.Views;

/// <summary>
/// 桌面端主窗口
/// </summary>
public partial class DesktopMainWindow : Window
{
    private readonly SettingViewModel _settings;

    public DesktopMainWindow()
    {
        InitializeComponent();

        var services = App.Services
            ?? throw new InvalidOperationException("App.Services 未初始化，无法创建主窗口。");

        DataContext = services.GetRequiredService<MainViewModel>();

        // 标题栏齿轮不认识主视图模型：设置页自己管页面栈，齿轮只切它的打开状态。
        _settings = services.GetRequiredService<SettingViewModel>();
        _settings.PropertyChanged += OnSettingsPropertyChanged;

        Closing += OnClosing;
    }

    /// <summary>退出时先释放播放服务，再释放容器，让单例的 Dispose/Flush 执行。</summary>
    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        App.Services?.GetService<IMusicService>()?.Dispose();
        (App.Services as IDisposable)?.Dispose();
    }

    /// <summary>在标题栏空白处按住左键拖动窗口。</summary>
    private void OnDragAreaPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);

        if (!point.Properties.IsLeftButtonPressed)
            return;

        // 双击标题栏切换最大化，与系统窗口行为一致。
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnSettingsClick(object? sender, RoutedEventArgs e) => _settings.ToggleCommand.Execute(null);

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingViewModel.IsOpen))
            return;

        if (_settings.IsOpen)
        {
            SettingsButton.Classes.Add("active");
        }
        else
        {
            SettingsButton.Classes.Remove("active");
        }
    }

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
