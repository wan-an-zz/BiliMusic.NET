using System;

namespace BiliMusicDotNet.Models.Settings;

/// <summary>设置值变化的事件参数。</summary>
/// <param name="key">变化项的键。</param>
/// <param name="oldValue">旧值。</param>
/// <param name="newValue">新值。</param>
public sealed class SettingChangedEventArgs(string key, object? oldValue, object? newValue) : EventArgs
{
    /// <summary>变化项的键。</summary>
    public string Key { get; } = key;

    /// <summary>旧值。</summary>
    public object? OldValue { get; } = oldValue;

    /// <summary>新值。</summary>
    public object? NewValue { get; } = newValue;
}
