using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>可配置的收藏夹成员判定：返回固定结果并记录查询过的 BV。</summary>
internal sealed class FakeFavoriteMembershipService : IFavoriteMembershipService
{
    /// <summary>判定结果。</summary>
    public bool Result { get; set; }

    /// <summary>按顺序记录查询过的 BV。</summary>
    public List<string> Queried { get; } = [];

    /// <inheritdoc />
    public Task<bool> IsInImportedFoldersAsync(string bvid, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Queried.Add(bvid);
        return Task.FromResult(Result);
    }
}
