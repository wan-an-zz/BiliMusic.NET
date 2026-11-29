using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Settings;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>不落盘的 <see cref="ISettingsService"/>：内存读写，可预置分区并记录变更。</summary>
internal sealed class FakeSettingsService : ISettingsService
{
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);

    /// <summary>预置的分区快照。</summary>
    public IReadOnlyList<SettingSectionSnapshot> Sections { get; init; } = [];

    /// <summary>按调用顺序记录被写入的键。</summary>
    public List<string> WrittenKeys { get; } = [];

    public event EventHandler<SettingChangedEventArgs>? Changed;

    public T Get<T>(SettingDefinition<T> definition) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(definition);
        return _values.TryGetValue(definition.Key, out var value) && value is T typed
            ? typed
            : definition.DefaultValue;
    }

    public void Set<T>(SettingDefinition<T> definition, T value) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(definition);
        _values.TryGetValue(definition.Key, out var old);
        _values[definition.Key] = value;
        WrittenKeys.Add(definition.Key);
        Changed?.Invoke(this, new SettingChangedEventArgs(definition.Key, old, value));
    }

    public Task FlushAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
