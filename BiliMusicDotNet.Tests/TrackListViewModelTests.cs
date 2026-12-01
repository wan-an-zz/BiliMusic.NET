using System.Net.Http;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Errors;
using BiliMusicDotNet.Models.Exceptions;
using BiliMusicDotNet.Models.Music;
using BiliMusicDotNet.Tests.Support;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 共享列表视图模型：分页去重、错误分类、先判取消、翻页暂停与播放类命令。
/// </summary>
public sealed class TrackListViewModelTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task 首页加载后按页追加并更新总数()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1"), Track("BV2")], HasMore: true, TotalCount: 3))
            .Page(2, new TrackListPage([Track("BV3")], HasMore: false, TotalCount: 3));
        using var vm = Create(source);

        await vm.LoadFirstPageAsync(Ct);

        Assert.Equal(2, vm.Items.Count);
        Assert.True(vm.HasMore);
        Assert.Equal(3, vm.TotalCount);
        Assert.False(vm.IsEmpty);

        await vm.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(3, vm.Items.Count);
        Assert.False(vm.HasMore);
        Assert.True(vm.ShowEndOfList);
    }

    [Fact]
    public async Task 按Bvid去重()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1"), Track("BV1")], HasMore: false));
        using var vm = Create(source);

        await vm.LoadFirstPageAsync(Ct);

        Assert.Single(vm.Items);
    }

    [Fact]
    public async Task 没有结果时显示空态()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([], HasMore: false));
        using var vm = Create(source);

        await vm.LoadFirstPageAsync(Ct);

        Assert.True(vm.IsEmpty);
        Assert.Equal(source.EmptyText, vm.EmptyText);
        Assert.Empty(vm.Items);
    }

    [Fact]
    public async Task 失败时按映射表给出文案与分类()
    {
        var source = new FakeTrackListSource { LoadException = new BiliApiException(-412, "拦截", "/x/test") };
        using var vm = Create(source);

        await vm.LoadFirstPageAsync(Ct);

        Assert.Equal("请求太频繁，稍后再试", vm.ErrorMessage);
        Assert.Equal(BiliErrorKind.RiskControl, vm.LastErrorKind);
        Assert.True(vm.HasError);
    }

    [Fact]
    public async Task 从未失败时分类为None()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1")], HasMore: false));
        using var vm = Create(source);

        await vm.LoadFirstPageAsync(Ct);

        Assert.Null(vm.ErrorMessage);
        Assert.Equal(BiliErrorKind.None, vm.LastErrorKind);
    }

    [Fact]
    public async Task 翻页失败不清空已有列表且暂停自动加载()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1"), Track("BV2")], HasMore: true));
        using var vm = Create(source);
        await vm.LoadFirstPageAsync(Ct);

        source.LoadException = new HttpRequestException("断网");
        await vm.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.Items.Count);
        Assert.NotNull(vm.ErrorMessage);
        Assert.False(vm.LoadMoreCommand.CanExecute(null));

        // 暂停期间继续滚动不会再发请求。
        var requested = source.RequestedPages.Count;
        await vm.LoadMoreCommand.ExecuteAsync(null);
        Assert.Equal(requested, source.RequestedPages.Count);
    }

    [Fact]
    public async Task 重试会按失败页重发请求()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1")], HasMore: true))
            .Page(2, new TrackListPage([Track("BV2")], HasMore: false));
        using var vm = Create(source);
        await vm.LoadFirstPageAsync(Ct);

        source.LoadException = new HttpRequestException("断网");
        await vm.LoadMoreCommand.ExecuteAsync(null);
        Assert.Equal([1, 2], source.RequestedPages.ToArray());

        source.LoadException = null;
        vm.RetryCommand.Execute(null);
        await MusicTestKit.WaitUntilAsync(() => !vm.IsLoading && vm.Items.Count == 2);

        Assert.Equal([1, 2, 2], source.RequestedPages.ToArray());
        Assert.Null(vm.ErrorMessage);
    }

    [Fact]
    public async Task 并发加载首页只发一次请求()
    {
        var gate = new TaskCompletionSource<TrackListPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new FakeTrackListSource { LoadOverride = (_, _) => gate.Task };
        using var vm = Create(source);

        var first = vm.LoadFirstPageAsync(Ct);
        var second = vm.LoadFirstPageAsync(Ct);

        Assert.Same(first, second);

        gate.SetResult(new TrackListPage([Track("BV1")], HasMore: false));
        await first;

        Assert.Single(source.RequestedPages);
    }

    [Fact]
    public async Task 页面主动取消不进入错误态()
    {
        var source = new FakeTrackListSource
        {
            LoadOverride = async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return new TrackListPage([], HasMore: false);
            },
        };
        using var vm = Create(source);
        using var cancellation = new CancellationTokenSource();

        var load = vm.LoadFirstPageAsync(cancellation.Token);
        cancellation.Cancel();
        await load;

        Assert.Null(vm.ErrorMessage);
        Assert.Equal(BiliErrorKind.None, vm.LastErrorKind);
        Assert.Empty(vm.Items);
    }

    [Fact]
    public async Task 播放入队下一首与播放全部()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1"), Track("BV2")], HasMore: false));
        var music = new FakeMusicService();
        var toast = new FakeToastService();
        using var vm = Create(source, music, toast);
        await vm.LoadFirstPageAsync(Ct);

        await vm.PlayCommand.ExecuteAsync(vm.Items[0]);
        Assert.Equal(["BV1"], music.Played);

        await vm.EnqueueCommand.ExecuteAsync(vm.Items[0]);
        Assert.Equal(["BV1"], Assert.Single(music.Inserted));

        await vm.PlayNextCommand.ExecuteAsync(vm.Items[1]);
        Assert.Equal(["BV2"], music.QueuedNext);
        Assert.Contains(toast.Shown, item => item.Message == "已加入下一首");

        await vm.PlayAllCommand.ExecuteAsync(null);
        Assert.Equal(["BV1", "BV2"], Assert.Single(music.Replaced));
        Assert.Contains(toast.Shown, item => item.Message == "已替换待播放列表");
    }

    [Fact]
    public async Task 播放全部会先加载所有页()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1")], HasMore: true))
            .Page(2, new TrackListPage([Track("BV2")], HasMore: false));
        var music = new FakeMusicService();
        using var vm = Create(source, music);
        await vm.LoadFirstPageAsync(Ct);

        await vm.PlayAllCommand.ExecuteAsync(null);

        Assert.Equal(["BV1", "BV2"], Assert.Single(music.Replaced));
    }

    [Fact]
    public void 空列表时播放全部不可执行()
    {
        using var vm = Create(new FakeTrackListSource());

        Assert.False(vm.PlayAllCommand.CanExecute(null));
    }

    [Fact]
    public async Task 当前歌变化经调度器更新高亮()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1"), Track("BV2")], HasMore: false));
        var music = new FakeMusicService();
        var ui = new FakeUiDispatcher();
        using var vm = Create(source, music, ui: ui);
        await vm.LoadFirstPageAsync(Ct);

        music.Current = Track("BV2");
        music.RaiseStateChanged();
        ui.RunAll();

        Assert.Equal("BV2", vm.CurrentBvid);
        Assert.True(vm.Items[1].IsCurrent);
        Assert.False(vm.Items[0].IsCurrent);
    }

    [Fact]
    public async Task 释放后不再响应播放状态事件()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1")], HasMore: false));
        var music = new FakeMusicService();
        var ui = new FakeUiDispatcher();
        var vm = Create(source, music, ui: ui);
        await vm.LoadFirstPageAsync(Ct);

        vm.Dispose();
        music.Current = Track("BV1");
        music.RaiseStateChanged();

        Assert.Empty(ui.Posted);
    }

    [Fact]
    public async Task 详情命令转交详情入口()
    {
        var source = new FakeTrackListSource()
            .Page(1, new TrackListPage([Track("BV1")], HasMore: false));
        var details = new FakeMusicDetailLauncher();
        using var vm = Create(source, details: details);
        await vm.LoadFirstPageAsync(Ct);

        await vm.OpenDetailCommand.ExecuteAsync(vm.Items[0]);

        Assert.Equal("BV1", Assert.Single(details.Opened).Bvid);
    }

    [Fact]
    public async Task 加载结果的界面写入经调度器转投()
    {
        var source = new FakeTrackListSource
        {
            LoadOverride = (_, _) => Task.Run(() => new TrackListPage([Track("BV1")], HasMore: false)),
        };
        var ui = new RecordingUiDispatcher();
        using var vm = Create(source, ui: ui);

        await vm.LoadFirstPageAsync(Ct);

        Assert.Single(vm.Items);
        Assert.True(ui.InvokeCount >= 2, "开始加载与写入结果都应经 IUiDispatcher 转投");
    }

    private static TrackListViewModel Create(
        FakeTrackListSource source,
        FakeMusicService? music = null,
        FakeToastService? toast = null,
        IUiDispatcher? ui = null,
        FakeMusicDetailLauncher? details = null,
        TrackListOptions? options = null)
        => new(
            source,
            music ?? new FakeMusicService(),
            new FakeCoverImageService(),
            ui ?? new FakeUiDispatcher(),
            toast ?? new FakeToastService(),
            details ?? new FakeMusicDetailLauncher(),
            options);

    private static MusicTrack Track(string bvid)
        => new(bvid, "标题 " + bvid, "UP", TimeSpan.FromSeconds(65));
}
