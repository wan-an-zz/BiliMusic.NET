using System.Collections.Generic;

namespace BiliMusicDotNet.Abstracts;

/// <summary>B 站 WBI 签名：纯函数，不碰网络、不缓存密钥。</summary>
public interface IWbiSigner
{
    /// <summary>
    /// 生成已百分号编码的完整 query 字符串（不含前导 <c>?</c>），包含业务参数、<c>wts</c> 与末尾的 <c>w_rid</c>。
    /// </summary>
    /// <param name="parameters">业务参数（不含 <c>wts</c> 与 <c>w_rid</c>）。</param>
    /// <param name="imgKey">img_key，来自 nav 接口的 img_url 文件名。</param>
    /// <param name="subKey">sub_key，来自 nav 接口的 sub_url 文件名。</param>
    /// <param name="timestampSeconds">秒级时间戳，作为 <c>wts</c> 参与排序与签名。</param>
    string BuildSignedQuery(
        IReadOnlyDictionary<string, string?> parameters,
        string imgKey,
        string subKey,
        long timestampSeconds);
}
