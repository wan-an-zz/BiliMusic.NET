using System;
using System.Collections.Generic;
using System.Linq;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Navigation;
using BiliMusicDotNet.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.ViewModels;

/// <summary>
/// 设置页：按功能模块声明的分区与定义生成编辑项，并由自己管理页面栈的压栈 / 出栈。
/// </summary>
public sealed partial class SettingViewModel : ViewModelBase, IDisposable
{
    private readonly IPageNavigator _navigator;
    private readonly ILogger<SettingViewModel> _logger;

    /// <summary>由容器创建。</summary>
    /// <param name="settings">设置读写入口。</param>
    /// <param name="navigator">页面栈。</param>
    /// <param name="logger">日志器。</param>
    public SettingViewModel(
        ISettingsService settings,
        IPageNavigator navigator,
        ILogger<SettingViewModel>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        _logger = logger ?? NullLogger<SettingViewModel>.Instance;

        Sections = settings.Sections
            .Select(snapshot => new SettingSectionViewModel(
                snapshot.Section.Title,
                snapshot.Definitions
                    .Select(definition => SettingEditorViewModel.Create(definition, settings))
                    .ToArray()))
            .ToArray();

        _navigator.Navigated += OnNavigated;
    }

    /// <summary>按分区打包好的编辑项；运行期不增删。</summary>
    public IReadOnlyList<SettingSectionViewModel> Sections { get; }

    /// <summary>是否有可显示的设置项。</summary>
    public bool HasSettings => Sections.Count > 0;

    /// <summary>是否显示空态提示。</summary>
    public bool IsEmpty => !HasSettings;

    /// <summary>设置页是否处于打开状态；由页面栈通知维护。</summary>
    [ObservableProperty]
    private bool _isOpen;

    /// <summary>打开或关闭设置页。</summary>
    [RelayCommand]
    private void Toggle()
    {
        if (IsOpen)
        {
            _navigator.Pop();
        }
        else
        {
            _navigator.Push(this);
        }
    }

    /// <summary>关闭设置页。</summary>
    [RelayCommand]
    private void Close()
    {
        if (IsOpen)
        {
            _navigator.Pop();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _navigator.Navigated -= OnNavigated;

        foreach (var editor in Sections.SelectMany(section => section.Editors))
        {
            editor.Dispose();
        }
    }

    private void OnNavigated(object? sender, PageNavigatedEventArgs e)
        => IsOpen = e.Current is SettingViewModel;
}
