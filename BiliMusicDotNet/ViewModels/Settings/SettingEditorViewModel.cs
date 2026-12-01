using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BiliMusicDotNet.ViewModels.Settings;

/// <summary>
/// 设置页的单个编辑项：把不可变定义映射成开关 / 下拉 / 滑杆 / 数字输入 / 文本框五种外观。
/// </summary>
/// <remarks>
/// 所有写入都经 <see cref="ISettingsService"/> 的强类型方法；滑杆在编辑器里防抖 300 毫秒再提交。
/// </remarks>
public abstract partial class SettingEditorViewModel : ObservableObject, IDisposable
{
    /// <summary>滑杆提交前的防抖时长。</summary>
    public static readonly TimeSpan SliderDebounce = TimeSpan.FromMilliseconds(300);

    private readonly Timer? _debounceTimer;
    private object _current = null!;
    private bool _hasPendingWrite;

    /// <summary>由工厂创建。</summary>
    protected SettingEditorViewModel(ISettingDefinition definition)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));

        if (IsSlider)
        {
            _debounceTimer = new Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);
        }
    }

    /// <summary>按定义的值类型创建一个编辑项。</summary>
    /// <param name="definition">设置定义。</param>
    /// <param name="settings">设置读写入口。</param>
    public static SettingEditorViewModel Create(ISettingDefinition definition, ISettingsService settings)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(settings);

        var factory = typeof(SettingEditorViewModel)
            .GetMethod(nameof(CreateCore), BindingFlags.NonPublic | BindingFlags.Static)!;
        var method = factory.MakeGenericMethod(definition.ValueType);
        return (SettingEditorViewModel)method.Invoke(null, [definition, settings])!;
    }

    /// <summary>原始定义。</summary>
    protected ISettingDefinition Definition { get; }

    /// <summary>显示名。</summary>
    public string Title => Definition.Title;

    /// <summary>补充说明。</summary>
    public string? Description => Definition.Description;

    /// <summary>是否显示补充说明。</summary>
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

    /// <summary>是否渲染为开关。</summary>
    public bool IsToggle => Definition.ValueType == typeof(bool);

    /// <summary>是否数值项。</summary>
    public bool IsNumber => IsNumeric(Definition.ValueType);

    /// <summary>是否渲染为下拉。</summary>
    public bool IsChoice => Definition.OptionViews.Count > 0;

    /// <summary>是否渲染为滑杆。</summary>
    public bool IsSlider => IsNumber && Definition.NumberEditor == SettingNumberEditor.Slider;

    /// <summary>是否渲染为数字输入框。</summary>
    public bool IsNumericInput => IsNumber && Definition.NumberEditor == SettingNumberEditor.Numeric;

    /// <summary>是否渲染为文本框。</summary>
    public bool IsText => Definition.ValueType == typeof(string) && Definition.OptionViews.Count == 0;

    /// <summary>下拉选项的标题。</summary>
    public IReadOnlyList<string> OptionTitles => Definition.OptionViews.Select(option => option.Title).ToArray();

    /// <summary>数值下限。</summary>
    public double Minimum => Definition.Minimum ?? 0;

    /// <summary>数值上限。</summary>
    public double Maximum => Definition.Maximum ?? 1;

    /// <summary>数值步长。</summary>
    public double Step => Definition.Step ?? 1;

    /// <summary>数字输入框的下限。</summary>
    public decimal NumericMinimum => (decimal)Minimum;

    /// <summary>数字输入框的上限。</summary>
    public decimal NumericMaximum => (decimal)Maximum;

    /// <summary>数字输入框的步长。</summary>
    public decimal NumericIncrement => (decimal)Step;

    /// <summary>开关值。</summary>
    public bool BoolValue
    {
        get => _current is true;
        set => Commit(value);
    }

    /// <summary>滑杆值；变化后防抖 300 毫秒才提交。</summary>
    public double DoubleValue
    {
        get => CurrentNumber;
        set => SetPending(value);
    }

    /// <summary>滑杆右侧的数值文本。</summary>
    public string DoubleText => CurrentNumber.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>整数输入值。</summary>
    public int IntValue
    {
        get => (int)CurrentNumber;
        set => Commit(value);
    }

    /// <summary>数字输入框绑定门面。</summary>
    public decimal? NumericValue
    {
        get => (decimal)CurrentNumber;
        set
        {
            if (value is { } number)
            {
                Commit(Convert.ToInt32(number, CultureInfo.InvariantCulture));
            }
        }
    }

    /// <summary>文本值。</summary>
    public string TextValue
    {
        get => _current as string ?? string.Empty;
        set => Commit(value ?? string.Empty);
    }

    /// <summary>下拉当前项，按标题读写。</summary>
    public string SelectedOptionTitle
    {
        get
        {
            foreach (var option in Definition.OptionViews)
            {
                if (Equals(option.Value, _current))
                {
                    return option.Title;
                }
            }

            return string.Empty;
        }
        set
        {
            foreach (var option in Definition.OptionViews)
            {
                if (string.Equals(option.Title, value, StringComparison.Ordinal))
                {
                    Commit(option.Value);
                    return;
                }
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_debounceTimer is null)
        {
            return;
        }

        _debounceTimer.Dispose();

        // 防抖期内的最后一次拖动不能因为页面关闭而丢失。
        if (_hasPendingWrite)
        {
            _hasPendingWrite = false;
            WriteValue(_current);
        }
    }

    /// <summary>从设置服务读取当前值。</summary>
    protected abstract object ReadValue();

    /// <summary>把值写回设置服务。</summary>
    protected abstract void WriteValue(object value);

    /// <summary>初始化当前值（不发通知）。</summary>
    protected void LoadInitial() => _current = ReadValue();

    private void SetPending(object value)
    {
        _current = value;
        _hasPendingWrite = true;
        RaiseValueChanged();
        _debounceTimer?.Change(SliderDebounce, Timeout.InfiniteTimeSpan);
    }

    private void Commit(object value)
    {
        _current = value;
        _hasPendingWrite = false;
        RaiseValueChanged();
        WriteValue(value);
    }

    /// <summary>当前值换算成数字；非数值项返回 0，隐藏控件的绑定求值不会抛异常。</summary>
    private double CurrentNumber => _current switch
    {
        double value => value,
        float value => value,
        decimal value => (double)value,
        long value => value,
        short value => value,
        int value => value,
        _ => 0,
    };

    private void RaiseValueChanged()
    {
        OnPropertyChanged(nameof(BoolValue));
        OnPropertyChanged(nameof(DoubleValue));
        OnPropertyChanged(nameof(DoubleText));
        OnPropertyChanged(nameof(IntValue));
        OnPropertyChanged(nameof(NumericValue));
        OnPropertyChanged(nameof(TextValue));
        OnPropertyChanged(nameof(SelectedOptionTitle));
    }

    private void OnDebounceElapsed(object? state)
    {
        _hasPendingWrite = false;
        WriteValue(_current);
    }

    private static bool IsNumeric(Type type)
        => type == typeof(int)
           || type == typeof(double)
           || type == typeof(float)
           || type == typeof(long)
           || type == typeof(short)
           || type == typeof(decimal);

    private static SettingEditorViewModel CreateCore<T>(ISettingDefinition definition, ISettingsService settings)
        where T : notnull
        => new TypedEditor<T>((SettingDefinition<T>)definition, settings);

    private sealed class TypedEditor<T> : SettingEditorViewModel where T : notnull
    {
        private readonly SettingDefinition<T> _definition;
        private readonly ISettingsService _settings;

        public TypedEditor(SettingDefinition<T> definition, ISettingsService settings)
            : base(definition)
        {
            _definition = definition;
            _settings = settings;
            LoadInitial();
        }

        protected override object ReadValue() => _settings.Get(_definition);

        protected override void WriteValue(object value)
        {
            var converted = value is T typed
                ? typed
                : (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture)!;

            _settings.Set(_definition, converted);
        }
    }
}
