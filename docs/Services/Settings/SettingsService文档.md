# 设置服务（ISettingsService）文档

> v2 设置机制：功能模块声明**不可变定义**，设置服务做**强类型读写**与原子落盘，
> 设置页只按定义渲染。旧的 `ISettingService` / `SettingItem` 机制已移除。

---

## 1. 技术栈

| 关注点 | 选型 | 说明 |
| --- | --- | --- |
| 定义 | `Models/Settings/SettingDefinition.cs` | `SettingSectionDefinition` / `SettingDefinition<T>` / `SettingOption<T>` |
| 接口 | `Abstracts/ISettingsService.cs` | `Get<T>` / `Set<T>` / `Changed` / `Sections` / `FlushAsync` |
| 实现 | `Services/Settings/SettingsService.cs` | 构造校验、夹取、选项校验、原子写盘、v1 迁移 |
| 注册 | `Services/Settings/SettingRegistrationExtensions.cs` | `AddSettings(section, definitions...)` |
| 文件 | `%LOCALAPPDATA%\BiliMusicDotNet\Settings\settings.json` | 与 v1 同一个文件原地升级 |
| 编辑器 | `ViewModels/Settings/SettingEditorViewModel.cs` | 开关 / 下拉 / 滑杆 / 数字 / 文本五种外观 |

---

## 2. 提交与测试

| 提交 | 内容 |
| --- | --- |
| `feat(contracts): 重构设置机制` | 定义、接口、引擎、注册扩展、假设置服务 |
| `test(contracts): 覆盖设置读写与迁移` | `SettingsServiceTests`、`SettingsMigrationTests` |
| `feat(contracts): 设置页改用强类型编辑器与页面栈` | 设置页迁移、旧机制删除 |
| `test(contracts): 覆盖设置页编辑器与页面栈` | `SettingEditorTests`、`SettingViewTests`、`SettingPageTests` |
| `feat(contracts): 让 MusicService 应用播放设置` | 播放服务读取默认音量 / 模式 / 随机 |
| `test(contracts): 覆盖播放设置接入` | `MusicServiceSettingsTests` |

### 测试用例

| 子功能 | 测试用例 |
| --- | --- |
| 默认值 / 强类型读写 | `SettingsServiceTests` 前三条 |
| 数值夹取、非法选项 | `数值越界被夹到区间内`、`非法选项不生效` |
| 重复键 / 未声明分区 | `重复键导致构造抛异常`、`未声明分区导致构造抛异常` |
| Changed 与即时落盘 | `Changed事件携带键与新旧值`、`每次Set立即落盘`、`枚举按名字落盘` |
| v1 迁移三断言 | `SettingsMigrationTests.版本1原地升级为版本2并生成备份` |
| 未知条目 / 坏文件 | `未知条目保留在legacy字段`、`坏文件用默认值且不覆盖原文件` |
| 五种编辑器与防抖 | `SettingEditorTests` 全部 |
| 播放服务接入 | `MusicServiceSettingsTests` 全部 |

---

## 3. API

~~~csharp
public sealed record SettingSectionDefinition(string Key, string Title, int Order);

public sealed class SettingDefinition<T> : ISettingDefinition where T : notnull
{
    public required string Key { get; init; }
    public required string SectionKey { get; init; }
    public required string Title { get; init; }
    public string? Description { get; init; }
    public required T DefaultValue { get; init; }
    public int Order { get; init; }
    public double? Minimum { get; init; }
    public double? Maximum { get; init; }
    public double? Step { get; init; }
    public SettingNumberEditor NumberEditor { get; init; } = SettingNumberEditor.Slider;
    public IReadOnlyList<SettingOption<T>> Options { get; init; } = [];
    public Func<T, T>? Normalize { get; init; }
}

public interface ISettingsService
{
    IReadOnlyList<SettingSectionSnapshot> Sections { get; }
    T Get<T>(SettingDefinition<T> definition) where T : notnull;
    void Set<T>(SettingDefinition<T> definition, T value) where T : notnull;
    event EventHandler<SettingChangedEventArgs>? Changed;
    Task FlushAsync(CancellationToken cancellationToken = default);
}
~~~

| 约定 | 内容 |
| --- | --- |
| 键 | 全局唯一；重复键或引用未声明分区在构造时抛 `InvalidOperationException` |
| 落盘 | `Set` 立即原子写盘（`.tmp` + Move）；服务不做防抖 |
| 防抖 | 只在滑杆编辑器里做（300 毫秒），防抖期间不发 `Changed`，提交时发一次 |
| 数值 | 写入时夹到 `Minimum`/`Maximum`；读取直接返回值或默认值 |
| 选项 | 不在 `Options` 里的值不生效（`Set` 忽略、读取回落默认值并记日志） |
| 枚举 | 按名字存（`JsonStringEnumConverter`） |
| 未知键 | 原样保留到 `legacy`，写回不丢 |
| v1 迁移 | 首次读取先复制 `settings.v1.bak`，再在同一文件写版本 2 |
| 坏文件 | 记日志、全部用默认值、**不覆盖原文件** |
| 依赖 | 设置服务不依赖任何业务服务；业务侧订阅 `Changed`，不反向注入 |

### 文件结构（版本 2）

~~~json
{
  "version": 2,
  "values": {
    "music.defaultVolume": 0.8,
    "music.mode": "RepeatAll"
  },
  "legacy": []
}
~~~

---

## 4. 最小使用示例

~~~csharp
// 1) 功能模块声明分区与定义
public static class MusicSettings
{
    public static readonly SettingSectionDefinition Section = new("music", "音乐播放", 20);

    public static readonly SettingDefinition<double> DefaultVolume = new()
    {
        Key = "music.defaultVolume",
        SectionKey = Section.Key,
        Title = "默认音量",
        DefaultValue = 0.8,
        Minimum = 0,
        Maximum = 1,
        Step = 0.05,
    };
}

// 2) 模块注册
services.AddSettings(MusicSettings.Section, MusicSettings.DefaultVolume);

// 3) 读写与订阅
var volume = _settings.Get(MusicSettings.DefaultVolume);
_settings.Set(MusicSettings.DefaultVolume, 0.6);

_settings.Changed += (_, e) =>
{
    if (e.Key == MusicSettings.DefaultVolume.Key && e.NewValue is double value)
    {
        ApplyVolume(value);
    }
};
~~~

---

## 5. 从 v1 迁移

| 项 | 旧（v1） | 新（v2） |
| --- | --- | --- |
| 身份 | 类型 + 名称 | 稳定字符串键 |
| 声明 | `ISetting.RegisterSettings()` 现造 | 模块持有不可变 `SettingDefinition<T>` |
| 编辑方式 | `SettingMethod` 枚举 | 由值类型与 `NumberEditor` 推导 |
| 存储 | `{ version, items: [{type,name,value}] }` | `{ version: 2, values: {...}, legacy: [...] }` |
| 文件路径 | `...\Settings\settings.json` | 同一路径原地升级 |

旧文件会在首次读取时备份为同目录的 `settings.v1.bak`；目前没有已知的旧身份映射，条目原样进 `legacy`。

---

## 6. 排错

| 现象 | 先查这里 |
| --- | --- |
| 启动即 `InvalidOperationException` | 设置键重复，或某个定义的 `SectionKey` 没注册 |
| 设置页不显示某分区 | 模块是否调用了 `AddSettings` |
| 改设置没生效 | 业务侧是否订阅了 `Changed`（设置服务不反向调用业务） |
| 旧设置值全丢 | 迁移备份是否存在；`legacy` 是否被保留 |
| 音量每次都回到 0.8 | `MusicService` 是否拿到了 `ISettingsService`（为 null 时会跳过默认值应用） |
