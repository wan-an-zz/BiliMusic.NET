using System;
using System.Collections.Generic;

namespace BiliMusicDotNet.Models.Settings;

/// <summary>设置分区：显示名与排序权重。</summary>
/// <param name="Key">分区键，必须与定义的 <see cref="ISettingDefinition.SectionKey"/> 对应。</param>
/// <param name="Title">显示名。</param>
/// <param name="Order">排序权重，升序。</param>
public sealed record SettingSectionDefinition(string Key, string Title, int Order);

/// <summary>数值项的编辑外观。</summary>
public enum SettingNumberEditor
{
    /// <summary>滑杆。</summary>
    Slider,

    /// <summary>数字输入框。</summary>
    Numeric,
}

/// <summary>候选项的非泛型门面，供界面按标题渲染。</summary>
public interface ISettingOption
{
    /// <summary>持久化值。</summary>
    object Value { get; }

    /// <summary>显示文案。</summary>
    string Title { get; }
}

/// <summary>一个候选值。</summary>
/// <param name="Value">持久化值。</param>
/// <param name="Title">显示文案。</param>
public sealed record SettingOption<T>(T Value, string Title) : ISettingOption where T : notnull
{
    object ISettingOption.Value => Value;

    string ISettingOption.Title => Title;
}

/// <summary>设置定义的非泛型门面。</summary>
public interface ISettingDefinition
{
    /// <summary>全局唯一键，持久化与改名解耦。</summary>
    string Key { get; }

    /// <summary>所属分区键。</summary>
    string SectionKey { get; }

    /// <summary>显示名。</summary>
    string Title { get; }

    /// <summary>补充说明。</summary>
    string? Description { get; }

    /// <summary>分区内排序权重，升序。</summary>
    int Order { get; }

    /// <summary>值类型。</summary>
    Type ValueType { get; }

    /// <summary>默认值的装箱形式。</summary>
    object DefaultValueObject { get; }

    /// <summary>数值下限；非数值项为 <see langword="null"/>。</summary>
    double? Minimum { get; }

    /// <summary>数值上限；非数值项为 <see langword="null"/>。</summary>
    double? Maximum { get; }

    /// <summary>数值步长；非数值项为 <see langword="null"/>。</summary>
    double? Step { get; }

    /// <summary>数值项的编辑外观。</summary>
    SettingNumberEditor NumberEditor { get; }

    /// <summary>候选项；开关与自由文本项为空集合。</summary>
    IReadOnlyList<ISettingOption> OptionViews { get; }
}

/// <summary>强类型设置定义：不可变，读写统一走 <c>ISettingsService</c>。</summary>
public sealed class SettingDefinition<T> : ISettingDefinition where T : notnull
{
    /// <summary>全局唯一键。</summary>
    public required string Key { get; init; }

    /// <summary>所属分区键。</summary>
    public required string SectionKey { get; init; }

    /// <summary>显示名。</summary>
    public required string Title { get; init; }

    /// <summary>补充说明。</summary>
    public string? Description { get; init; }

    /// <summary>默认值。</summary>
    public required T DefaultValue { get; init; }

    /// <summary>分区内排序权重，升序。</summary>
    public int Order { get; init; }

    /// <summary>数值下限；越界一律夹到区间内。</summary>
    public double? Minimum { get; init; }

    /// <summary>数值上限。</summary>
    public double? Maximum { get; init; }

    /// <summary>数值步长。</summary>
    public double? Step { get; init; }

    /// <summary>数值项的编辑外观：默认滑杆。</summary>
    public SettingNumberEditor NumberEditor { get; init; } = SettingNumberEditor.Slider;

    /// <summary>候选值；枚举与受限字符串项必须声明。</summary>
    public IReadOnlyList<SettingOption<T>> Options { get; init; } = [];

    /// <summary>写入前的归一化函数。</summary>
    public Func<T, T>? Normalize { get; init; }

    /// <inheritdoc />
    public Type ValueType => typeof(T);

    /// <inheritdoc />
    public object DefaultValueObject => DefaultValue;

    /// <inheritdoc />
    public IReadOnlyList<ISettingOption> OptionViews => Options;
}
