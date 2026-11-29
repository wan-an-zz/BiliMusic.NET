using System.Threading;
using System.Threading.Tasks;

namespace BiliMusicDotNet.Abstracts;

/// <summary>收藏夹成员判定：只判定本次应用导入过的收藏夹，未导入的夹视为 false。</summary>
public interface IFavoriteMembershipService
{
    /// <summary>判断某首歌曲是否在已导入的收藏夹里。</summary>
    /// <param name="bvid">B 站视频 BV 号。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>在已导入的收藏夹里时为 <see langword="true"/>。</returns>
    Task<bool> IsInImportedFoldersAsync(string bvid, CancellationToken cancellationToken = default);
}
