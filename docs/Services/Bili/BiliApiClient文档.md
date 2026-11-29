# B 站请求客户端（IBiliApiClient）文档

> 新功能（收藏夹、搜索、歌词）不再各自拼 HTTP：统一走这里的域名、UA、Cookie、
> WBI 签名、节流与错误码约定。播放服务仍用自己的 `HttpClient`，本批不改。

---

## 1. 技术栈

| 关注点 | 选型 | 说明 |
| --- | --- | --- |
| 接口 | `Abstracts/IBiliApiClient.cs`、`Abstracts/IWbiSigner.cs` | 共享层 |
| 常量 | `Models/Bili/BiliWebConstants.cs` | 域名、UA、Referer 只在这里定义 |
| 实现 | `Services/BiliApiClient.cs`、`Services/WbiSigner.cs` | 客户端负责网络与缓存，签名是纯函数 |
| 序列化 | `System.Text.Json` | 返回 `JsonElement`，内部 `Clone()` 后脱离文档 |
| 时间 | 注入 `TimeProvider` | 节流与密钥过期可测试 |
| 错误 | `Models/Exceptions/BiliApiException.cs` + `Abstracts/BiliErrorMessages.cs` | 分类与文案统一 |

---

## 2. 提交与测试

| 提交 | 内容 |
| --- | --- |
| `feat(contracts): 新增 WBI 签名` | `IWbiSigner`、`WbiSigner`、`BiliWebConstants` |
| `test(contracts): 覆盖 WBI 签名` | `WbiSignerTests` |
| `feat(contracts): 新增 B 站错误分类与文案` | `BiliErrorKind`、`BiliErrorMessages` |
| `test(contracts): 覆盖错误分类与文案` | `BiliErrorMessagesTests` |
| `feat(contracts): 新增 B 站请求客户端` | `IBiliApiClient`、`BiliApiClient`、DI 注册 |
| `test(contracts): 覆盖 B 站请求客户端` | `BiliApiClientTests` |

### 测试入口

~~~powershell
dotnet run --project .\BiliMusicDotNet.Tests\BiliMusicDotNet.Tests.csproj -p:UsedAvaloniaProducts=""
~~~

| 子功能 | 测试用例 |
| --- | --- |
| 固定输入固定签名 | `WbiSignerTests.固定数据出固定签名` |
| 键按 Ordinal 排序 / 空格编码 / 剥特殊字符 / wts 参与 | `WbiSignerTests` 其余 5 条 |
| Cookie、UA、Referer | `BiliApiClientTests.携带CookieUA与默认Referer` |
| 未登录请求抛 -101 | `BiliApiClientTests.未登录请求需要登录时抛101` |
| buvid3 只取一次 | `BiliApiClientTests.buvid3只取一次` |
| -412 / -352 / -799 重试规则 | `负412退避后重试一次`、`负352重取密钥并退避两次`、`负799不重试` |
| 错误码与 HTTP 映射 | `非0业务码抛出BiliApiException`、`HTTP503映射为负503`、`响应非JSON映射为负1000` |
| data 缺失返回 Null / Clone 语义 | `data缺失返回Null`、`返回的JsonElement在文档释放后仍可用` |
| 节流与 SkipThrottle | `节流使两次请求间隔不小于300毫秒`、`SkipThrottle时不等待` |
| 错误分类 8 行映射 | `BiliErrorMessagesTests` 全部 |

---

## 3. API

~~~csharp
public sealed record BiliApiRequestOptions(
    bool RequireLogin = false,
    bool UseWbi = false,
    string? Referer = null,
    TimeSpan? Timeout = null,
    bool SkipThrottle = false);

public interface IBiliApiClient
{
    Task<JsonElement> GetAsync(
        string path,
        IReadOnlyDictionary<string, string?> query,
        BiliApiRequestOptions? options = null,
        CancellationToken cancellationToken = default);
}

public interface IWbiSigner
{
    string BuildSignedQuery(
        IReadOnlyDictionary<string, string?> parameters,
        string imgKey,
        string subKey,
        long timestampSeconds);
}
~~~

| 约定 | 内容 |
| --- | --- |
| 域名/UA/Referer | 固定取 `BiliWebConstants`；`options.Referer` 可覆盖 |
| Cookie | 有凭据就带 `CookieHeader`；`RequireLogin` 且无凭据直接抛 `-101` |
| buvid3 | Cookie 里没有时先取一次 `/x/frontend/finger/spi`，内存缓存；失败不缓存 |
| WBI | 密钥取自 `/x/web-interface/nav` 的裸响应（未登录也有效），缓存 6 小时 |
| 签名 | `BuildSignedQuery` 返回**已编码**的完整 query，调用方不得二次编码 |
| 响应 | 顶层必须是对象；`code != 0` 抛 `BiliApiException(code, message, path)`；`data` 缺失返回 `JsonValueKind.Null` |
| HTTP 非 2xx | 抛 `BiliApiException(-(int)statusCode, ...)`（503 → -503） |
| 非 JSON | 抛 `BiliApiException(-1000, ...)` |
| 重试 | -412：500 毫秒后重试一次；-352：清密钥重取，退避 1 秒、2 秒共两次；-799：不重试；网络异常：不重试 |
| 节流 | 进程内全局最小间隔 300 毫秒 + 同域并发 1；`SkipThrottle` 仅测试与离线回放 |
| 日志 | 只记 path、code、耗时；**不记 Cookie / SESSDATA / 完整 URL** |
| 登录态 | 业务层只经 `ILoginStateService` 判断登录态与取 mid，不直读凭据 |

### 错误文案映射

| 条件 | Kind | Describe |
| --- | --- | --- |
| -412 | RiskControl | 请求太频繁，稍后再试 |
| -352 | RiskControl | B 站校验未通过，稍后再试（不含"重新登录"） |
| -799 | RiskControl | 请求被限流，稍后再试 |
| -101 / -403 | Auth | 登录已失效，请重新登录 |
| HttpRequestException / IOException / SocketException | Network | 网络不稳定，检查网络后重试 |
| TaskCanceledException（超时） | Network | 请求超时，稍后再试 |
| 其它业务码 | Server | B 站忙，稍后再试 |
| 其余 | Unknown | 出了点问题，稍后再试 |

`BiliErrorKind.None` 是第一个成员（值 0），只表示"从未失败"；判断有无错误请看 `ErrorMessage == null`。

---

## 4. 最小使用示例

~~~csharp
// 搜索（需要 WBI）
var data = await _client.GetAsync(
    "/x/web-interface/wbi/search/type",
    new Dictionary<string, string?>
    {
        ["search_type"] = "video",
        ["keyword"] = "久经石让",
        ["page"] = "1",
        ["page_size"] = "20",
    },
    new BiliApiRequestOptions(UseWbi: true),
    cancellationToken);

// 收藏夹（需要登录）
var favorites = await _client.GetAsync(
    "/x/v3/fav/resource/list",
    new Dictionary<string, string?>
    {
        ["media_id"] = mediaId,
        ["pn"] = "1",
        ["ps"] = "20",
        ["order"] = "mtime",
    },
    new BiliApiRequestOptions(RequireLogin: true),
    cancellationToken);

// 接口失败时的统一处理
try
{
    await LoadAsync();
}
catch (Exception ex) when (ex is not OperationCanceledException)
{
    ErrorMessage = BiliErrorMessages.Describe(ex);   // 内联提示，不再另弹 Toast
    LastErrorKind = BiliErrorMessages.Classify(ex);
}
~~~

---

## 5. 排错

| 现象 | 先查这里 |
| --- | --- |
| 一律 -101 | 凭据是否真的加载了；`RequireLogin` 是否用在了公开接口上 |
| -352 反复出现 | 密钥缓存是否被清掉了；签名 query 是否被调用方二次编码 |
| 请求很慢 | 节流是全局 300 毫秒，批量请求要排队；测试可加 `SkipThrottle: true` |
| 返回的 JSON 读不到 | 是否在 `JsonDocument` 释放后才访问（客户端已 Clone，自己解析要留意） |
