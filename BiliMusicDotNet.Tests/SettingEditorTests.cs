using System.Threading;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Settings;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels.Settings;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 设置编辑器：五种外观的读写、非法选项与滑杆防抖。
/// </summary>
public sealed class SettingEditorTests
{
    [Fact]
    public void 五种外观由定义类型决定()
    {
        var service = new FakeSettingsService();
        using var toggle = Create(service, ToggleDefinition);
        using var choice = Create(service, ChoiceDefinition);
        using var slider = Create(service, SliderDefinition);
        using var numeric = Create(service, NumericDefinition);
        using var text = Create(service, TextDefinition);

        Assert.True(toggle.IsToggle);
        Assert.True(choice.IsChoice);
        Assert.True(slider.IsSlider);
        Assert.True(numeric.IsNumericInput);
        Assert.True(text.IsText);
        Assert.Equal(["第一", "第二"], choice.OptionTitles);
    }

    [Fact]
    public void 开关读写()
    {
        var service = new FakeSettingsService();
        using var editor = Create(service, ToggleDefinition);

        Assert.True(editor.BoolValue);

        editor.BoolValue = false;

        Assert.False(editor.BoolValue);
        Assert.False(service.Get(ToggleDefinition));
        Assert.Contains(ToggleDefinition.Key, service.WrittenKeys);
    }

    [Fact]
    public void 下拉按标题读写()
    {
        var service = new FakeSettingsService();
        using var editor = Create(service, ChoiceDefinition);

        Assert.Equal("第一", editor.SelectedOptionTitle);

        editor.SelectedOptionTitle = "第二";

        Assert.Equal("第二", editor.SelectedOptionTitle);
        Assert.Equal(DemoChoice.Second, service.Get(ChoiceDefinition));
    }

    [Fact]
    public void 非法选项不生效()
    {
        var service = new FakeSettingsService();
        using var editor = Create(service, ChoiceDefinition);

        editor.SelectedOptionTitle = "不存在";

        Assert.Equal("第一", editor.SelectedOptionTitle);
        Assert.Empty(service.WrittenKeys);
    }

    [Fact]
    public async Task 滑杆防抖后只提交一次()
    {
        var service = new FakeSettingsService();
        using var editor = Create(service, SliderDefinition);
        var changes = 0;
        service.Changed += (_, _) => Interlocked.Increment(ref changes);

        editor.DoubleValue = 0.3;
        editor.DoubleValue = 0.6;
        editor.DoubleValue = 0.9;

        // 防抖期间既不落值也不发 Changed。
        Assert.Empty(service.WrittenKeys);
        Assert.Equal(0, Volatile.Read(ref changes));

        await MusicTestKit.WaitUntilAsync(() => service.WrittenKeys.Count == 1, TimeSpan.FromSeconds(5));

        Assert.Single(service.WrittenKeys);
        Assert.Equal(0.9, service.Get(SliderDefinition));
        Assert.Equal(1, Volatile.Read(ref changes));
    }

    [Fact]
    public void 数字输入立即提交()
    {
        var service = new FakeSettingsService();
        using var editor = Create(service, NumericDefinition);

        editor.NumericValue = 120;

        Assert.Equal(120, editor.IntValue);
        Assert.Equal(120, service.Get(NumericDefinition));
        Assert.Contains(NumericDefinition.Key, service.WrittenKeys);
    }

    [Fact]
    public void 文本读写()
    {
        var service = new FakeSettingsService();
        using var editor = Create(service, TextDefinition);

        editor.TextValue = "hello";

        Assert.Equal("hello", editor.TextValue);
        Assert.Equal("hello", service.Get(TextDefinition));
    }

    private static SettingEditorViewModel Create(ISettingsService service, ISettingDefinition definition)
        => SettingEditorViewModel.Create(definition, service);

    private static readonly SettingDefinition<bool> ToggleDefinition = new()
    {
        Key = "test.toggle",
        SectionKey = "test",
        Title = "开关",
        DefaultValue = true,
    };

    private static readonly SettingDefinition<DemoChoice> ChoiceDefinition = new()
    {
        Key = "test.choice",
        SectionKey = "test",
        Title = "选项",
        DefaultValue = DemoChoice.First,
        Options =
        [
            new(DemoChoice.First, "第一"),
            new(DemoChoice.Second, "第二"),
        ],
    };

    private static readonly SettingDefinition<double> SliderDefinition = new()
    {
        Key = "test.slider",
        SectionKey = "test",
        Title = "滑杆",
        DefaultValue = 0.5,
        Minimum = 0,
        Maximum = 1,
        Step = 0.1,
    };

    private static readonly SettingDefinition<int> NumericDefinition = new()
    {
        Key = "test.numeric",
        SectionKey = "test",
        Title = "数字",
        DefaultValue = 50,
        Minimum = 0,
        Maximum = 500,
        Step = 10,
        NumberEditor = SettingNumberEditor.Numeric,
    };

    private static readonly SettingDefinition<string> TextDefinition = new()
    {
        Key = "test.text",
        SectionKey = "test",
        Title = "文本",
        DefaultValue = string.Empty,
    };

    private enum DemoChoice
    {
        First,
        Second,
    }
}
