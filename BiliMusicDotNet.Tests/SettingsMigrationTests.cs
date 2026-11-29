using System.Text.Json;
using BiliMusicDotNet.Models.Settings;
using BiliMusicDotNet.Services.Settings;
using BiliMusicDotNet.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 设置迁移：版本 1 原地升级为版本 2、旧文件备份、未知条目保留与坏文件容错。
/// </summary>
public sealed class SettingsMigrationTests
{
    private static readonly SettingSectionDefinition Section = new("demo", "演示", 10);

    private static readonly SettingDefinition<bool> Toggle = new()
    {
        Key = "demo.toggle",
        SectionKey = Section.Key,
        Title = "开关",
        DefaultValue = true,
    };

    [Fact]
    public void 版本1原地升级为版本2并生成备份()
    {
        using var directory = new TempDirectory();
        var path = WriteV1(
            directory,
            """
            {
              "version": 1,
              "items": [
                { "type": "Old.Registrant", "name": "old.item", "value": 42 }
              ]
            }
            """);

        var service = Create(directory);

        // 三者一起断言：路径不变、内容已是版本 2、同目录存在备份。
        Assert.Equal(
            Path.Combine(directory.Path, "BiliMusicDotNet", "Settings", "settings.json"),
            SettingsService.ResolveFilePath(directory.Path));
        Assert.True(File.Exists(path));
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(2, document.RootElement.GetProperty("version").GetInt32());
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "settings.v1.bak")));

        // 没有已知映射，定义仍用默认值。
        Assert.True(service.Get(Toggle));
    }

    [Fact]
    public void 未知条目保留在legacy字段()
    {
        using var directory = new TempDirectory();
        var path = WriteV1(
            directory,
            """
            {
              "version": 1,
              "items": [
                { "type": "Old.Registrant", "name": "old.item", "value": 42 }
              ]
            }
            """);

        _ = Create(directory);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var legacy = document.RootElement.GetProperty("legacy").EnumerateArray().ToArray();
        var entry = Assert.Single(legacy);
        Assert.Equal("Old.Registrant", entry.GetProperty("type").GetString());
        Assert.Equal("old.item", entry.GetProperty("name").GetString());
        Assert.Equal(42, entry.GetProperty("value").GetInt32());
    }

    [Fact]
    public void 坏文件用默认值且不覆盖原文件()
    {
        using var directory = new TempDirectory();
        var path = SettingsService.ResolveFilePath(directory.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{not json");

        var service = Create(directory);

        Assert.True(service.Get(Toggle));
        Assert.Equal("{not json", File.ReadAllText(path));
    }

    private static SettingsService Create(TempDirectory directory)
        => new(directory.Path, [Toggle], [Section], NullLogger<SettingsService>.Instance);

    private static string WriteV1(TempDirectory directory, string json)
    {
        var path = SettingsService.ResolveFilePath(directory.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
        return path;
    }
}
