using Avalonia.Headless.XUnit;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.DependencyInjection;
using BiliMusicDotNet.Desktop.Services;
using BiliMusicDotNet.Models.Settings;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Services.Settings;
using BiliMusicDotNet.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 容器装配：主注册能构建、四个模块可调用、共享服务各一份、空实现可解析。
/// </summary>
public sealed class ModuleRegistrationTests
{
    [AvaloniaFact]
    public void 主容器能构建且四个模块可调用()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBiliMusicDotNet();
        services.AddPlaybackUi().AddFavorites().AddSearch().AddLyrics();

        // 平台头负责的部分：测试里补上与生产一致的加密实现。
        services.AddSingleton<IEncryptService, DpapiEncryptService>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
        });

        Assert.NotNull(provider.GetRequiredService<IPageNavigator>());
    }

    [Fact]
    public void 测试容器共享服务各一份()
    {
        using var provider = (ServiceProvider)HeadlessServices.Build();

        Assert.Same(provider.GetRequiredService<IPageNavigator>(), provider.GetRequiredService<IPageNavigator>());
        Assert.NotNull(provider.GetRequiredService<ILoginStateService>());
        Assert.NotNull(provider.GetRequiredService<IToastService>());
        Assert.NotNull(provider.GetRequiredService<ISettingsService>());
        Assert.NotNull(provider.GetRequiredService<IFavoriteMembershipService>());
        Assert.NotNull(provider.GetRequiredService<ICoverImageService>());
        Assert.NotNull(provider.GetRequiredService<ILocalStorage>());
    }

    [Fact]
    public void 详情入口默认是空实现()
    {
        using var provider = (ServiceProvider)HeadlessServices.Build();

        Assert.IsType<NoopMusicDetailLauncher>(provider.GetRequiredService<IMusicDetailLauncher>());
    }

    [Fact]
    public void 播放模块注册了音乐设置()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBiliMusicDotNet();
        services.AddSingleton<IEncryptService, DpapiEncryptService>();

        var definitions = services
            .Where(descriptor => descriptor.ServiceType == typeof(ISettingDefinition))
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<ISettingDefinition>()
            .ToArray();
        var sections = services
            .Where(descriptor => descriptor.ServiceType == typeof(SettingSectionDefinition))
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<SettingSectionDefinition>()
            .ToArray();

        Assert.Contains(MusicSettings.Section, sections);
        Assert.Contains(MusicSettings.DefaultVolume, definitions);
        Assert.Contains(MusicSettings.HistoryLimit, definitions);
    }

    [Fact]
    public void 重复设置键构造即失败()
    {
        var section = new SettingSectionDefinition("dup", "重复", 0);
        var first = new SettingDefinition<bool>
        {
            Key = "dup.key",
            SectionKey = "dup",
            Title = "A",
            DefaultValue = true,
        };
        var second = new SettingDefinition<bool>
        {
            Key = "dup.key",
            SectionKey = "dup",
            Title = "B",
            DefaultValue = false,
        };

        Assert.Throws<InvalidOperationException>(() =>
            new SettingsService([first, second], [section], NullLogger<SettingsService>.Instance));
    }
}
