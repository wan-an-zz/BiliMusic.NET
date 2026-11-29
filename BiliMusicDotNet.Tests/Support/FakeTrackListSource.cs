using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>可配置的列表数据源：按页号返回固定结果，可注入异常或自定义加载逻辑。</summary>
internal sealed class FakeTrackListSource : ITrackListSource
{
    private readonly Dictionary<int, TrackListPage> _pages = new();

    /// <inheritdoc />
    public string EmptyText { get; init; } = "没有找到歌曲";

    /// <inheritdoc />
    public int PageSize { get; init; } = 20;

    /// <summary>按顺序记录请求过的页号。</summary>
    public List<int> RequestedPages { get; } = [];

    /// <summary>非空时每次加载都抛出它。</summary>
    public System.Exception? LoadException { get; set; }

    /// <summary>非空时替代默认分页逻辑。</summary>
    public System.Func<int, CancellationToken, Task<TrackListPage>>? LoadOverride { get; set; }

    /// <summary>配置某一页的返回。</summary>
    public FakeTrackListSource Page(int page, TrackListPage slice)
    {
        _pages[page] = slice;
        return this;
    }

    /// <inheritdoc />
    public Task<TrackListPage> LoadPageAsync(int page, CancellationToken cancellationToken = default)
    {
        RequestedPages.Add(page);
        cancellationToken.ThrowIfCancellationRequested();

        if (LoadException is not null)
        {
            throw LoadException;
        }

        if (LoadOverride is not null)
        {
            return LoadOverride(page, cancellationToken);
        }

        return Task.FromResult(_pages.TryGetValue(page, out var slice)
            ? slice
            : new TrackListPage([], HasMore: false));
    }
}
