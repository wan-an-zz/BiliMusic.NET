using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Controls;
using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 共享歌曲列表控件：行模板、失效行禁用、当前曲目高亮、错误条与到底提示。
/// </summary>
public sealed class TrackListControlTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [AvaloniaFact]
    public async Task 行模板渲染标题时长与UP主()
    {
        var viewModel = Create(new FakeTrackListSource().Page(1, new TrackListPage([Track("BV1")], HasMore: false)));
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        var row = Assert.Single(Rows(control));
        var texts = row.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
        Assert.Contains("标题 BV1", texts);
        Assert.Contains("UP", texts);
        Assert.Contains("1:05", texts);
    }

    [AvaloniaFact]
    public async Task 失效稿件禁用该行所有操作()
    {
        var viewModel = Create(
            new FakeTrackListSource().Page(1, new TrackListPage([Track("BV1", available: false)], HasMore: false)));
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        var row = Assert.Single(Rows(control));
        var buttons = row.GetVisualDescendants().OfType<Button>().ToArray();
        Assert.NotEmpty(buttons);
        Assert.All(buttons, button => Assert.False(button.IsEnabled));
    }

    [AvaloniaFact]
    public async Task 当前曲目高亮该行()
    {
        var viewModel = Create(new FakeTrackListSource().Page(1, new TrackListPage([Track("BV1")], HasMore: false)));
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        viewModel.Items[0].IsCurrent = true;
        await Task.Yield();

        Assert.Contains("current", Assert.Single(Rows(control)).Classes);
    }

    [AvaloniaFact]
    public async Task 错误条显示文案与重试按钮()
    {
        var source = new FakeTrackListSource { LoadException = new HttpRequestException("断网") };
        var viewModel = Create(source);
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        var texts = control.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
        Assert.Contains(viewModel.ErrorMessage, texts);

        var retry = control.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "重试"));
        var requests = source.RequestedPages.Count;
        retry.Command!.Execute(null);

        Assert.True(source.RequestedPages.Count > requests);
    }

    [AvaloniaFact]
    public async Task 没有更多时显示到底文案()
    {
        var viewModel = Create(new FakeTrackListSource().Page(1, new TrackListPage([Track("BV1")], HasMore: false)));
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        var end = control.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == viewModel.EndOfListText);
        Assert.True(end.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task 空列表显示空态文案()
    {
        var viewModel = Create(new FakeTrackListSource().Page(1, new TrackListPage([], HasMore: false)));
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        var empty = control.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == viewModel.EmptyText);
        Assert.True(empty.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task 详情按钮转交详情入口()
    {
        var details = new FakeMusicDetailLauncher();
        var viewModel = Create(new FakeTrackListSource().Page(1, new TrackListPage([Track("BV1")], HasMore: false)), details);
        await viewModel.LoadFirstPageAsync(Ct);
        var control = await MountAsync(viewModel);

        var detail = Rows(control)[0].GetVisualDescendants().OfType<Button>()
            .Single(button => Equals(button.Content, "详情"));
        detail.Command!.Execute(viewModel.Items[0]);
        await Task.Yield();

        Assert.Equal("BV1", Assert.Single(details.Opened).Bvid);
    }

    private static Grid[] Rows(Control control)
        => control.GetVisualDescendants().OfType<Grid>()
            .Where(grid => grid.Classes.Contains("track-row"))
            .ToArray();

    private static async Task<TrackListControl> MountAsync(TrackListViewModel viewModel)
    {
        var control = new TrackListControl { DataContext = viewModel };

        // ListBoxItem/ScrollBar 模板里的图形是主题共享对象，跨测试宿主会撞线程亲和性；
        // 这些用例断言的都不是滚动行为，关掉滚动条即可稳定挂载。
        var rows = control.GetLogicalDescendants().OfType<ListBox>().Single();
        ScrollViewer.SetVerticalScrollBarVisibility(rows, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(rows, ScrollBarVisibility.Disabled);

        await HeadlessViewHost.MountAsync(control, 900, 600);
        return control;
    }

    private static TrackListViewModel Create(
        FakeTrackListSource source,
        FakeMusicDetailLauncher? details = null)
        => new(
            source,
            new FakeMusicService(),
            new FakeCoverImageService(),
            new FakeUiDispatcher(),
            new FakeToastService(),
            details ?? new FakeMusicDetailLauncher());

    private static MusicTrack Track(string bvid, bool available = true)
        => new(bvid, "标题 " + bvid, "UP", TimeSpan.FromSeconds(65), IsAvailable: available);
}
