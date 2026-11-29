namespace BiliMusicDotNet.Models.Errors;

/// <summary>B 站请求失败的错误分类；<see cref="None"/> 必须是第一个成员（值 0）。</summary>
public enum BiliErrorKind
{
    /// <summary>从未失败或尚无分类；不承担“无错误”语义。</summary>
    None,

    /// <summary>风控拦截或签名校验未通过。</summary>
    RiskControl,

    /// <summary>签名失效（当前无错误码映射，保留以备将来区分）。</summary>
    Signature,

    /// <summary>网络不稳定或请求超时。</summary>
    Network,

    /// <summary>登录态缺失或已失效。</summary>
    Auth,

    /// <summary>服务端繁忙或其它业务错误。</summary>
    Server,

    /// <summary>未识别的错误。</summary>
    Unknown,
}
