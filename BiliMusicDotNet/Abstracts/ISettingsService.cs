using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Models.Settings;

namespace BiliMusicDotNet.Abstracts;

/// <summary>强类型设置读写入口：定义不可变，读写按定义走，界面不认识业务类型。</summary>
public interface ISettingsService
{
    /// <summary>按分区聚合的定义快照，供设置页渲染。</summary>
    IReadOnlyList<SettingSectionSnapshot> Sections { get; }

    /// <summary>读取当前值；未设置时返回定义默认值。</summary>
    T Get<T>(SettingDefinition<T> definition) where T : notnull;

    /// <summary>写入并立即落盘；非法选项不生效。</summary>
    void Set<T>(SettingDefinition<T> definition, T value) where T : notnull;

    /// <summary>设置值变化时触发。</summary>
    event EventHandler<SettingChangedEventArgs>? Changed;

    /// <summary>等待所有写入落盘；<see cref="Set{T}"/> 已即时落盘，正常路径无需调用。</summary>
    Task FlushAsync(CancellationToken cancellationToken = default);
}

/// <summary>一个分区及其定义。</summary>
/// <param name="Section">分区元数据。</param>
/// <param name="Definitions">该分区下的定义，已按 Order 排序。</param>
public sealed record SettingSectionSnapshot(
    SettingSectionDefinition Section,
    IReadOnlyList<ISettingDefinition> Definitions);
