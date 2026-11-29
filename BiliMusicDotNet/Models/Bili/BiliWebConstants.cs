namespace BiliMusicDotNet.Models.Bili;

/// <summary>B 站网页端请求使用的固定常量：域名、UA 与 Referer。</summary>
public static class BiliWebConstants
{
    /// <summary>B 站接口域名。</summary>
    public const string ApiOrigin = "https://api.bilibili.com";

    /// <summary>默认 Referer。</summary>
    public const string Referer = "https://www.bilibili.com";

    /// <summary>网页端 UA，与播放服务保持一致。</summary>
    public const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/131.0.0.0 Safari/537.36";
}
