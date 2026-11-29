using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="IFavoriteMembershipService"/> 的默认实现：永远返回 false。
/// </summary>
/// <remarks>
/// 收藏夹分支会注册真实实现，DI 后注册覆盖先注册。
/// </remarks>
public sealed class AlwaysFalseFavoriteMembershipService : IFavoriteMembershipService
{
    /// <inheritdoc />
    public Task<bool> IsInImportedFoldersAsync(string bvid, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(false);
    }
}
