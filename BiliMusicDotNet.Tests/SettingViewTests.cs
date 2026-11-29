using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Layout;
using BiliMusicDotNet.Models.Settings;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels;
using BiliMusicDotNet.Views;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 设置页桌面分支：按新编辑器渲染五种控件、空态、返回与底部留白。
/// </summary>
/// <remarks>
/// 测试项目只跑 Windows Headless，因此覆盖 <c>OnPlatform</c> 的桌面分支；
/// Android 的 SliverPage 分支靠 Android 构建与实机验收。
/// </remarks>
public sealed class SettingViewTests
{
    private static readonly SettingSectionDefinition Section = new("test", "测试分区", 10);

    [AvaloniaFact]
    public async Task 分区渲染为分组标题()
    {
        var viewModel = NewViewModel([ToggleDefinition]);
        var view = await MountAsync(viewModel);

        Assert.Single(view.GetVisualDescendants().OfType<SukiUI.Controls.GroupBox>());
        Assert.Contains(
            view.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Text == Section.Title);
    }

    [AvaloniaFact]
    public async Task 开关项渲染ToggleSwitch()
    {
        var view = await MountAsync(NewViewModel([ToggleDefinition]));

        Assert.Single(view.GetVisualDescendants().OfType<ToggleSwitch>());
    }

    [AvaloniaFact]
    public async Task 选项项渲染ComboBox并列出标题()
    {
        var view = await MountAsync(NewViewModel([ChoiceDefinition]));

        var combo = Assert.Single(view.GetVisualDescendants().OfType<ComboBox>());
        Assert.Equal(["第一", "第二"], combo.ItemsSource!.Cast<string>().ToArray());
    }

    [AvaloniaFact]
    public async Task 数值项渲染滑杆与数字输入()
    {
        var view = await MountAsync(NewViewModel([SliderDefinition, NumericDefinition]));

        // 模板里五种控件都在，只有与定义匹配的那一个可见。
        Assert.Single(view.GetVisualDescendants().OfType<Slider>(), slider => slider.IsEffectivelyVisible);
        Assert.Single(view.GetVisualDescendants().OfType<NumericUpDown>(), input => input.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task 文本项渲染TextBox()
    {
        var view = await MountAsync(NewViewModel([TextDefinition]));

        Assert.Single(view.GetVisualDescendants().OfType<TextBox>());
    }

    [AvaloniaFact]
    public async Task 没有设置项时显示空态提示()
    {
        // 没有任何分区时才是真正的空态。
        var service = new FakeSettingsService();
        var view = await MountAsync(new SettingViewModel(service, new PageNavigator()));

        var empty = view.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == "暂无可配置的设置项");
        Assert.True(empty.IsVisible);
    }

    [AvaloniaFact]
    public async Task 点击返回会把设置页出栈()
    {
        var navigator = new PageNavigator();
        var viewModel = NewViewModel([ToggleDefinition], navigator);
        navigator.Push(viewModel);
        var view = await MountAsync(viewModel);
        var back = view.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == "DesktopBackButton");

        back.Command!.Execute(null);

        Assert.Null(navigator.Current);
    }

    [AvaloniaFact]
    public async Task 桌面底部留白引用布局常量()
    {
        var view = await MountAsync(NewViewModel([ToggleDefinition]));

        var grid = view.FindControl<Grid>("DesktopContentGrid");
        Assert.NotNull(grid);
        Assert.Equal(LayoutMetrics.OverlayBottomInset, grid!.Margin.Bottom);
    }

    [AvaloniaFact]
    public async Task 切换开关会写回设置服务()
    {
        var service = new FakeSettingsService
        {
            Sections = [new SettingSectionSnapshot(Section, [ToggleDefinition])],
        };
        var view = await MountAsync(new SettingViewModel(service, new PageNavigator()));
        var toggle = Assert.Single(view.GetVisualDescendants().OfType<ToggleSwitch>());

        toggle.IsChecked = false;
        await Task.Yield();

        Assert.False(service.Get(ToggleDefinition));
        Assert.Contains(ToggleDefinition.Key, service.WrittenKeys);
    }

    private static SettingViewModel NewViewModel(
        ISettingDefinition[] definitions,
        PageNavigator? navigator = null)
    {
        var service = new FakeSettingsService
        {
            Sections = [new SettingSectionSnapshot(Section, definitions)],
        };

        return new SettingViewModel(service, navigator ?? new PageNavigator());
    }

    private static async Task<SettingView> MountAsync(SettingViewModel viewModel)
    {
        var view = new SettingView { DataContext = viewModel };
        await HeadlessViewHost.MountAsync(view, 800, 600);
        return view;
    }

    private static readonly SettingDefinition<bool> ToggleDefinition = new()
    {
        Key = "test.toggle",
        SectionKey = Section.Key,
        Title = "演示开关",
        DefaultValue = true,
    };

    private static readonly SettingDefinition<DemoChoice> ChoiceDefinition = new()
    {
        Key = "test.choice",
        SectionKey = Section.Key,
        Title = "演示选项",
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
        SectionKey = Section.Key,
        Title = "演示滑杆",
        DefaultValue = 0.5,
        Minimum = 0,
        Maximum = 1,
        Step = 0.1,
    };

    private static readonly SettingDefinition<int> NumericDefinition = new()
    {
        Key = "test.numeric",
        SectionKey = Section.Key,
        Title = "演示数字",
        DefaultValue = 50,
        Minimum = 0,
        Maximum = 500,
        Step = 10,
        NumberEditor = SettingNumberEditor.Numeric,
    };

    private static readonly SettingDefinition<string> TextDefinition = new()
    {
        Key = "test.text",
        SectionKey = Section.Key,
        Title = "演示文本",
        DefaultValue = string.Empty,
    };

    private enum DemoChoice
    {
        First,
        Second,
    }
}
