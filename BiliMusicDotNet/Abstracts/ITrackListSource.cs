using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Abstracts;

/// <summary>歌曲列表的数据源：收藏夹夹内页与搜索结果页共用同一套列表逻辑。</summary>
public interface ITrackListSource
{
    /// <summary>空态文案。</summary>
    string EmptyText { get; }

    /// <summary>每页条数。</summary>
    int PageSize { get; }

    /// <summary>加载第 <paramref name="page"/> 页（从 1 开始）。</summary>
    Task<TrackListPage> LoadPageAsync(int page, CancellationToken cancellationToken = default);

    /// <summary>逐页加载全部结果；最多 50 页或 1000 条，空页或没有更多时终止。</summary>
    async Task<IReadOnlyList<MusicTrack>> LoadAllAsync(
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        const int maxPages = 50;
        const int maxItems = 1000;

        var all = new List<MusicTrack>();
        for (var page = 1; page <= maxPages; page++)
        {
            var slice = await LoadPageAsync(page, cancellationToken).ConfigureAwait(false);
            all.AddRange(slice.Items);

            if (all.Count > maxItems)
            {
                all.RemoveRange(maxItems, all.Count - maxItems);
            }

            progress?.Report(all.Count);

            if (slice.Items.Count == 0 || !slice.HasMore || all.Count >= maxItems)
            {
                return all;
            }
        }

        return all;
    }
}

/// <summary>共享列表的行为选项。</summary>
/// <param name="PlayAllLoadsAllPages">播放全部前是否先把所有页加载完。</param>
/// <param name="ShowEnqueue">是否显示"加入队列"。</param>
/// <param name="ShowPlayNext">是否显示"下一首播放"。</param>
/// <param name="ShowDetail">是否显示"详情"。</param>
/// <param name="EndOfListText">列表到底的文案。</param>
public sealed record TrackListOptions(
    bool PlayAllLoadsAllPages = true,
    bool ShowEnqueue = true,
    bool ShowPlayNext = true,
    bool ShowDetail = true,
    string EndOfListText = "没有更多了");
