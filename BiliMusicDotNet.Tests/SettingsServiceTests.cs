using System.Text.Json;
using BiliMusicDotNet.Models.Settings;
using BiliMusicDotNet.Services.Settings;
using BiliMusicDotNet.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 设置引擎：强类型读写、默认值、数值夹取、选项校验、重复键、Changed 与即时落盘。
/// </summary>
public sealed class SettingsServiceTests
{
    [Fact]
    public void 没有文件时返回默认值()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);

        Assert.True(service.Get(Toggle));
        Assert.Equal(0.5, service.Get(Volume));
        Assert.Equal(DemoChoice.First, service.Get(Choice));
    }

    [Fact]
    public void 强类型读写往返()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);

        service.Set(Volume, 0.8);
        service.Set(Toggle, false);
        service.Set(Choice, DemoChoice.Second);

        Assert.Equal(0.8, service.Get(Volume));
        Assert.False(service.Get(Toggle));
        Assert.Equal(DemoChoice.Second, service.Get(Choice));
    }

    [Fact]
    public void 数值越界被夹到区间内()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);

        service.Set(Volume, 5);
        Assert.Equal(1, service.Get(Volume));

        service.Set(Volume, -3);
        Assert.Equal(0, service.Get(Volume));
    }

    [Fact]
    public void 非法选项不生效()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);
        service.Set(Choice, DemoChoice.Second);

        service.Set(Choice, (DemoChoice)99);

        Assert.Equal(DemoChoice.Second, service.Get(Choice));
    }

    [Fact]
    public void 重复键导致构造抛异常()
    {
        using var directory = new TempDirectory();
        var duplicate = new SettingDefinition<bool>
        {
            Key = Toggle.Key,
            SectionKey = Section.Key,
            Title = "重复",
            DefaultValue = false,
        };

        Assert.Throws<InvalidOperationException>(() =>
            new SettingsService(directory.Path, [Toggle, duplicate], [Section], NullLogger<SettingsService>.Instance));
    }

    [Fact]
    public void 未声明分区导致构造抛异常()
    {
        using var directory = new TempDirectory();
        var orphan = new SettingDefinition<bool>
        {
            Key = "orphan.item",
            SectionKey = "missing",
            Title = "孤儿",
            DefaultValue = false,
        };

        Assert.Throws<InvalidOperationException>(() =>
            new SettingsService(directory.Path, [orphan], [Section], NullLogger<SettingsService>.Instance));
    }

    [Fact]
    public void Changed事件携带键与新旧值()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);
        SettingChangedEventArgs? args = null;
        service.Changed += (_, e) => args = e;

        service.Set(Volume, 0.9);

        Assert.NotNull(args);
        Assert.Equal(Volume.Key, args!.Key);
        Assert.Equal(0.5, args.OldValue);
        Assert.Equal(0.9, args.NewValue);
    }

    [Fact]
    public void 每次Set立即落盘()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);

        service.Set(Volume, 0.7);

        var path = SettingsService.ResolveFilePath(directory.Path);
        Assert.True(File.Exists(path));
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(2, document.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(0.7, document.RootElement.GetProperty("values").GetProperty(Volume.Key).GetDouble());
    }

    [Fact]
    public void 枚举按名字落盘()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);

        service.Set(Choice, DemoChoice.Second);

        var path = SettingsService.ResolveFilePath(directory.Path);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("Second", document.RootElement.GetProperty("values").GetProperty(Choice.Key).GetString());
    }

    [Fact]
    public void 重新构造后读回已保存的值()
    {
        using var directory = new TempDirectory();
        Create(directory).Set(Volume, 0.25);

        var reloaded = Create(directory);

        Assert.Equal(0.25, reloaded.Get(Volume));
    }

    [Fact]
    public void Sections按分区与项的顺序排序()
    {
        using var directory = new TempDirectory();
        var service = new SettingsService(
            directory.Path,
            [Volume, Toggle],
            [new SettingSectionDefinition("demo", "演示", 10), new SettingSectionDefinition("later", "后置", 20)],
            NullLogger<SettingsService>.Instance);

        Assert.Equal(["demo", "later"], service.Sections.Select(section => section.Section.Key).ToArray());
        Assert.Equal([Toggle.Key, Volume.Key], service.Sections[0].Definitions.Select(definition => definition.Key).ToArray());
    }

    [Fact]
    public async Task FlushAsync可调用()
    {
        using var directory = new TempDirectory();
        var service = Create(directory);

        await service.FlushAsync(TestContext.Current.CancellationToken);

        Assert.True(service.Get(Toggle));
    }

    private static readonly SettingSectionDefinition Section = new("demo", "演示", 10);

    private static readonly SettingDefinition<bool> Toggle = new()
    {
        Key = "demo.toggle",
        SectionKey = Section.Key,
        Title = "开关",
        DefaultValue = true,
    };

    private static readonly SettingDefinition<double> Volume = new()
    {
        Key = "demo.volume",
        SectionKey = Section.Key,
        Title = "音量",
        DefaultValue = 0.5,
        Minimum = 0,
        Maximum = 1,
        Step = 0.1,
    };

    private static readonly SettingDefinition<DemoChoice> Choice = new()
    {
        Key = "demo.choice",
        SectionKey = Section.Key,
        Title = "选项",
        DefaultValue = DemoChoice.First,
        Options =
        [
            new(DemoChoice.First, "第一"),
            new(DemoChoice.Second, "第二"),
        ],
    };

    private static SettingsService Create(TempDirectory directory)
        => new(directory.Path, [Toggle, Volume, Choice], [Section], NullLogger<SettingsService>.Instance);

    private enum DemoChoice
    {
        First,
        Second,
    }
}
