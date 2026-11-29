# MusicService 文档

音乐播放的唯一入口：播放列表、地址解析、BASS 输出、异步预取与自动切歌都在 `MusicService` 内收口。
调用方只依赖 `IMusicService`，不接触播放地址、BASS 句柄或原生库。

## 1. 技术栈

- .NET 10 / C# latest。
- ManagedBass 4.0.2 + BASS 2.4 原生库（Windows x64、Android 四个 ABI）。
- `Microsoft.Extensions.DependencyInjection`、`Microsoft.Extensions.Logging`。
- xUnit v3.2.2（Microsoft.Testing.Platform，`dotnet run` 运行）。
- B 站公开接口：`/x/web-interface/view`、`/x/player/playurl`。

## 2. 文件布局

| 文件 | 职责 |
| --- | --- |
| `BiliMusicDotNet/Abstracts/IMusicService.cs` | 公开接口 |
| `BiliMusicDotNet/Abstracts/IAudioEngine.cs` | 内部音频引擎接口，测试可替换 |
| `BiliMusicDotNet/Models/Music/MusicTrack.cs` | 曲目模型 |
| `BiliMusicDotNet/Models/Music/MusicStreamInfo.cs` | 解析后的地址与元数据（internal） |
| `BiliMusicDotNet/Models/Music/MusicPlaybackState.cs` | 播放状态 |
| `BiliMusicDotNet/Models/Music/PlaylistInsertPosition.cs` | 插入位置 |
| `BiliMusicDotNet/Models/Music/MusicStateChangedEventArgs.cs` | 状态事件参数 |
| `BiliMusicDotNet/Models/Music/MusicPlaybackFailedEventArgs.cs` | 失败事件参数 |
| `BiliMusicDotNet/Models/Exceptions/MusicPlaybackException.cs` | BASS 失败异常（internal） |
| `BiliMusicDotNet/Services/MusicService.cs` | 播放列表、解析、预取、自动切歌 |
| `BiliMusicDotNet/Services/BassAudioEngine.cs` | BASS 建流、播放控制、结束同步 |
| `BiliMusicDotNet/Services/HttpFileSource.cs` | FileProcedures 的 HTTP Range 数据源与块缓存 |
| `BiliMusicDotNet/DependencyInjection/ServiceCollectionExtensions.cs` | `IMusicService` 单例注册 |
| `tools/MusicProbe/` | 真机/离线验证探针 |
| `tools/fetch-bass.ps1` | 原生库下载与部署 |

## 3. 公开 API

~~~csharp
public interface IMusicService : IDisposable
{
    IReadOnlyList<MusicTrack> Playlist { get; }
    MusicTrack? Current { get; }
    MusicPlaybackState State { get; }
    TimeSpan Position { get; }
    TimeSpan Duration { get; }

    event EventHandler<MusicStateChangedEventArgs>? StateChanged;
    event EventHandler<MusicPlaybackFailedEventArgs>? PlaybackFailed;

    Task InsertMusicsAsync(IEnumerable<string> bvs, bool isBeginning = false, CancellationToken ct = default);
    Task ReplacePlaylistAsync(IEnumerable<string> bvs, CancellationToken ct = default);
    Task<bool> SelectMusicAsync(string bvid, CancellationToken ct = default);
    Task<bool> TogglePlayPauseAsync(CancellationToken ct = default);
    Task RemoveMusicsAsync(IEnumerable<string> bvs, CancellationToken ct = default);
    Task<bool> PauseAsync(CancellationToken ct = default);
    Task<bool> ResumeAsync(CancellationToken ct = default);
    Task<bool> PlayNextAsync(CancellationToken ct = default);
    Task<bool> PlayPreviousAsync(CancellationToken ct = default);
    Task<bool> PlayPlaylistMusicAsync(string bvid, CancellationToken ct = default);
    Task<bool> PlayMusicAsync(string bvid, CancellationToken ct = default);
    Task<bool> InsertAndPlayAsync(IEnumerable<string> bvs, PlaylistInsertPosition position, CancellationToken ct = default);
}
~~~

内部方法 `GetPlaybackUrlAsync` 只供服务内部、测试与探针诊断使用，不进入公开接口。

### 3.1 方法语义

| 方法 | 行为 |
| --- | --- |
| `InsertMusicsAsync` | 去重后插入首/尾；已存在的 BV 移动到目标位置；仅当 `Current` 为空时自动播放第一首 |
| `ReplacePlaylistAsync` | 立即停止并释放当前流，清空列表后按输入顺序载入；非空自动播放第一首，空列表停在 `Idle` |
| `SelectMusicAsync` | 只准备流不播放，成功时状态为 `Paused`；BV 不在列表返回 `false` |
| `TogglePlayPauseAsync` | 播放中则暂停，否则继续 |
| `RemoveMusicsAsync` | 删除指定 BV；批量包含当前曲目时抛 `InvalidOperationException`，整批不执行 |
| `PauseAsync` / `ResumeAsync` | 无当前曲目返回 `false`；`Resume` 在流已结束或断流时从头重建 |
| `PlayNextAsync` / `PlayPreviousAsync` | 首尾不循环，越界返回 `false` |
| `PlayPlaylistMusicAsync` | 选中曲必须在列表内，否则抛 `ArgumentException`；若它是当前曲目的下一首，先 `PlayNext` 再移到第一位，避免重复 `Resume`；若是当前曲目，只移动并继续，不重建流；否则先移到第一位再 `Select + Resume` |
| `PlayMusicAsync` | 不在列表时插入首位；已在列表时移动到首位；当前曲目已在播放则只移动不重启 |
| `InsertAndPlayAsync` | 按 `Beginning/End/AfterCurrent` 插入或移动，然后播放本批第一首 |

## 4. 状态与事件

`MusicPlaybackState`：`Idle`、`Loading`、`Playing`、`Paused`、`Stopped`、`Failed`。

- `StateChanged`：播放列表、当前曲目、状态或元数据变化时触发；参数里的 `Playlist` 是快照。
- `PlaybackFailed`：用户可见的加载/播放失败触发；预取失败只记日志。
- 事件在调用线程或线程池线程、且已释放操作锁后派发；处理器可以安全地再次调用本服务，但仍应尽快返回，UI 需自行转投 UI 线程。

## 5. 播放地址解析

### 5.1 请求流程

1. `GET https://api.bilibili.com/x/web-interface/view?bvid={bvid}`
   - 读取 `data.cid`、`title`、`owner.name`、`duration`。
2. `GET https://api.bilibili.com/x/player/playurl?bvid={bvid}&cid={cid}&qn=0&fnver=0&fnval=16&fourk=1`
   - 读取 `data.dash.audio`，按 `bandwidth` 取最高档，同时保留 `baseUrl` 与 `backupUrl`。

请求头：

- `Referer: https://www.bilibili.com`
- `Origin: https://www.bilibili.com`
- 现代桌面浏览器 UA。
- `Cookie`：仅当 `ICredentialService.Current` 非空且请求发往 `api.bilibili.com` 时附加；BASS 的音频请求不带 Cookie。

### 5.2 为什么用 FileProcedures 而不是 URL 流

`dash.audio` 返回的是分片 `m4s`（fragmented MP4）。实测 BASS 的 `BASS_StreamCreateURL` 对这类直链返回 `FileFormat`，
即使附加 Referer/UA 或使用 `StreamDownloadBlocks` 也一样；同一文件下载到本地后 `BASS_StreamCreateFile` 能正常播放。

改用 `Bass.CreateStream(StreamSystem.NoBuffer, ..., FileProcedures)` 后，BASS 会调用 `Seek` 解析 MP4 索引，
实测可以直接播放 DASH `m4s`（48 kHz / 双声道）。`StreamSystem.Buffer` 不会调用 `Seek`，因此不适用。

`HttpFileSource` 用 HTTP Range 请求实现这四个回调：512 KB 块、12 MB 内存缓存，并支持随机定位。

### 5.3 地址规整与缓存

- `//` 开头补 `https:`；非回环的 `http://` 升级为 `https://`；回环地址保留 http 供本地验证。
- 主地址与 `backupUrl` 去重后按顺序保存；引擎逐个建流，前一个失败才尝试下一个，全部失败才抛异常。
- 全部地址失败时的异常只包含序号与主机名，不包含路径、查询串或完整签名 URL。
- 播放地址缓存默认 5 分钟；并发请求同一 BV 复用同一个 in-flight 任务。
- 缓存过期或失败后重新请求；风控/业务码错误不自动重试。
- 解析成功后以 Debug 级别记录 bvid、音质、带宽、MIME 与主机名，不输出完整带签名的 URL。

## 6. 播放列表语义

- BV 去空白后校验；空值抛 `ArgumentException`，集合为 `null` 抛 `ArgumentNullException`。
- 同一 BV 不重复：先把本次输入涉及的 BV 从列表移除，再按输入顺序插入目标位置。
- `isBeginning=true` 插入列表首，输入 `[A, B]` 的最终顺序仍是 `A、B`；否则插入列表尾。
- `AfterCurrent` 插入当前曲目之后；当前为空时退化为首位。
- 当前曲目被移动时 `Current` 不变、播放不中断，只更新位置。
- 自动播放只发生在 `Current == null` 且列表非空时，播放列表第一首。
- 不做循环、不做播完自动删除；列表播完即停，循环由调用方负责。
- 删除当前曲目是禁止操作；批量包含当前曲目时整批不删除。

## 7. 自动切歌

触发链：

~~~text
BASS 播放到流末尾
  → BassAudioEngine 的 SyncFlags.End 回调
  → 引擎抛出 PlaybackEnded(generation)
  → MusicService 投递到线程池
  → HandlePlaybackEndedAsync 获取操作锁
  → 守卫检查
  → 下一首 Select + Resume；尾曲则 Stopped
~~~

守卫条件（全部满足才切歌）：

1. 服务未释放。
2. 事件代次等于引擎当前代次；旧流的迟到事件忽略。
3. 状态为 `Playing`；`Paused`、`Loading`、`Stopped`、`Failed`、`Idle` 都忽略。
4. `Current` 非空且仍在列表中。

行为：

- 存在下一首：走与手动 `PlayNext` 相同的 `SelectCore + ResumeCore` 路径。
- 已是尾曲：状态设为 `Stopped`，不循环、不删除、不回头。
- 下一首加载失败：触发 `PlaybackFailed`，停在 `Stopped` 或 `Failed`，不自动重试。
- 暂停期间数据源不再发起请求，不会因为连接保活超时而触发 `End`；守卫仍会忽略非 `Playing` 状态的事件。
- `ReplacePlaylistAsync` 会先 `Unload` 并使代次自增，旧流的结束事件随后到达也会被忽略。

## 8. BASS 文件回调

- `Bass.Init()` 在首次建流时执行；构造函数只创建引擎对象与音频 HTTP 客户端，不初始化声卡。
- `HttpFileSource` 先用 HEAD 获取长度；HEAD 不可用时请求 `Range: bytes=0-0`，从 `Content-Range` 取总长度。
- 四个 FileProcedures 回调：
  - `Length` 返回总字节数；
  - `Read` 按当前位置从块缓存或 HTTP Range 取数据；
  - `Seek` 改绝对偏移，BASS 解析 m4s 索引依赖它；
  - `Close` 释放 `HttpFileSource`。
- 建流：`Bass.CreateStream(StreamSystem.NoBuffer, BassFlags.Default, procedures)`。
- 建流失败时 BASS 不会调用 `Close`，引擎手动释放 source；成功后才释放旧流。
- 结束同步：`Bass.ChannelSetSync(handle, SyncFlags.End, 0, callback)`。回调第一个参数是同步器句柄，第二个才是频道句柄，只接受本次建流且代次仍为当前的流。
- 同步器注册失败时释放新流并抛 `MusicPlaybackException`，旧流保持不变；不会静默丢掉自动切歌。
- `Unload` 释放流并使代次自增；`ReplacePlaylist` 与 `Dispose` 使用。
- 暂停只保留流；继续时流仍可播放则直接 `Play(false)`，流已结束则从头重新建流播放当前曲目。
- 块缓存上限 12 MB；服务器忽略 Range 返回 200 时，整文件缓存作为回退；单次 Range 请求遇瞬时异常重试一次。

## 9. 预取

- 触发点：当前曲目变化、插入/删除/整表替换、指定曲播放移动（包括“选中当前曲目”分支）、`InsertAndPlayAsync` 的当前曲目分支、上下首、自动切歌后。
- 只预取 `view + playurl` 的解析结果，不预下载音频、不建流。
- 预取结果进入与内部解析相同的缓存；播放下一首时优先复用。
- 删除已预取的下一首、插入当前与下一首之间、整表替换时，取消旧预取并重算。
- 预取失败只记日志；成功后回填标题/UP/时长并触发 `StateChanged`。

## 10. 线程与释放

- 所有公开操作由 `SemaphoreSlim` 串行化；进入操作时会链接服务级取消令牌。
- `Playlist` 返回快照数组，避免 UI 线程读到正在修改的列表。
- 事件先入队，操作锁释放后再派发；处理器抛异常只记日志，不打断服务。
- `Dispose` 先取消服务级令牌与预取、解绑事件，再等操作锁 5 秒；等到后停止并释放流与 `HttpClient`。
- 等待超时说明仍有操作在使用资源，此时跳过 `BassAudioEngine`/`HttpClient` 释放以避免 use-after-dispose，并记录警告；重复调用幂等。
- 释放后公开方法抛 `ObjectDisposedException`。

## 11. 测试

共 244 条测试，其中音乐相关 86 条（含 4 条真实 BASS 回归）；权威入口：

~~~powershell
dotnet run --project ./BiliMusicDotNet.Tests/BiliMusicDotNet.Tests.csproj -p:UsedAvaloniaProducts=""
~~~

| 测试文件 | 覆盖 |
| --- | --- |
| `MusicUrlTests.cs` | 请求头/Cookie、DASH 音质选择、协议相对/回环地址、业务码/脏响应、缓存/并发 |
| `MusicFileSourceTests.cs` | 文件回调源：HEAD 长度、Range 分块、Seek、EOF、HEAD 失败回退、200 整文件回退、瞬时失败重试 |
| `MusicPlaylistTests.cs` | 首尾插入、重复 BV 移动、自动播放边界、当前曲目保护、元数据回填 |
| `MusicReplacePlaylistTests.cs` | 整表替换、停流、去重、空表、迟到结束事件、失败保留新表、预取重置 |
| `MusicPlaybackTests.cs` | 暂停继续、上下首、Select、任意曲目播放、三种插入播放位置、失败回滚、Dispose |
| `MusicPlaylistPlayTests.cs` | 下一首先切后移、非下一首先移后播、当前曲不重启、失败不移动 |
| `MusicAutoAdvanceTests.cs` | 代次/状态守卫、尾曲停止、失败出口、事件路径、连续迟到事件 |
| `MusicPauseResumeTests.cs` | 正常恢复不重建、流结束后从头重建、暂停不切歌 |
| `MusicPrefetchTests.cs` | 只解析不建流、删除后重算、当前曲目分支重算、元数据回填、失败不触发事件、复用缓存 |
| `MusicBackupUrlTests.cs` | 主地址失败回退备用地址、全部失败返回 false 且不切换、错误不含完整地址 |
| `MusicBassEndTests.cs` | 真实 BASS + 本地 HTTP WAV：短曲触发 `PlaybackEnded`、主地址失败回退、全部失败脱敏、第一首播完自动切第二首；缺 bass.dll 时 Skip |
| `MusicProbeLogicTests.cs` | 探针断言到退出码的映射、`--wait-end` 预算不短于时长加余量 |

测试替身与本地设施：

- `Support/FakeAudioEngine.cs`：记录每次地址尝试与成功建流，可模拟主/备地址失败与播完事件。
- `Support/LocalAudioServer.cs`：回环 TcpListener HTTP 服务，支持 HEAD 与 Range。
- `Support/ShortAudio.cs`：生成两秒 PCM WAV。
- `Support/MusicResponses.cs`：view 与 DASH audio 的固定响应。
- `Support/MusicTestKit.cs`：构造服务、轮询等待、按 BV 统计请求。

`FakeAudioEngine` 只能验证编排，无法覆盖 BASS 的结束回调；结束/自动切歌的真实回归在
`MusicBassEndTests` 与 `MusicProbe` 的默认短曲断言中。

## 12. 提交映射

| 提交 | 内容 |
| --- | --- |
| `chore(deps): 引入 ManagedBass 依赖` | `Directory.Packages.props`、核心 csproj |
| `feat(music): 新增音乐服务接口与模型` | `IMusicService`、模型、事件参数、内部异常与引擎接口 |
| `feat(music): 实现音乐播放服务与 BASS 引擎` | `MusicService`、`BassAudioEngine`、DI、`InternalsVisibleTo` |
| `build(music): 新增 BASS 原生库获取与部署` | `fetch-bass.ps1`、平台 csproj、`.gitignore` |
| `test(music): 新增音乐服务测试` | 9 个测试文件与 Support 替身 |
| `test(music): 新增音乐播放探针` | `tools/MusicProbe`、README、解决方案项 |
| `docs(music): 新增音乐服务文档` | 本文与测试 README 更新 |
| `feat(music): 改用文件回调读取 DASH 音频` | `HttpFileSource`、`BassAudioEngine`、DASH 解析恢复 |
| `test(music): 覆盖文件回调数据源` | `MusicFileSourceTests`、`MusicUrlTests`、测试替身 |
| `test(music): 探针适配文件回调` | 诊断模式、探针源码链接与说明 |
| `docs(music): 更新文件回调说明` | 本文、测试 README、探针 README |
| `fix(music): 修正 BASS 结束回调并支持播放地址回退` | 结束回调参数、同步器注册失败回滚、地址列表回退、删除不可用续播偏移、事件锁外派发、`Dispose` 超时不释放资源、Range 重试、预取补算 |
| `test(music): 覆盖真实 BASS 结束、备用地址与预取回归` | `MusicBassEndTests`、`MusicBackupUrlTests`、`MusicProbeLogicTests`、`LocalAudioServer`、`ShortAudio`、测试项目 bass.dll 复制与既有测试调整 |
| `fix(music): 修正探针诊断退出码与等待超时` | `MusicProbe` 诊断退出码、自然结束断言、代理、等待预算、NuGet 审计 |
| `docs(music): 同步播放语义与探针说明` | 本文、测试 README、探针 README |
| `chore: 恢复设置页面文档与解决方案 BOM` | 恢复 `docs/UI/设置页面文档.md`、还原 `BiliMusicDotNet.sln` 的 BOM |

## 13. 最小使用示例

~~~csharp
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddBiliMusicDotNet();

using var provider = services.BuildServiceProvider();
var music = provider.GetRequiredService<IMusicService>();

music.StateChanged += (_, e) =>
    Console.WriteLine($"{e.State}: {e.Current?.Title ?? "(无)"}");

await music.InsertMusicsAsync(["BV1aJaz6yEgq", "BV1cupJ6EEff"]);
await Task.Delay(TimeSpan.FromSeconds(10));
await music.PlayNextAsync();
await music.PauseAsync();
await music.ResumeAsync();
await music.ReplacePlaylistAsync([]);
~~~

需要登录态时，先从 `ICredentialService` 读回凭据再构造/使用服务；未登录时匿名播放可用，但码率可能被降级。

## 14. 原生库部署

~~~powershell
pwsh -File tools/fetch-bass.ps1          # 首次或缺失时
pwsh -File tools/fetch-bass.ps1 -Force   # 强制重新下载
~~~

- Windows：`bass.dll` 复制到 `tools/MusicProbe/native/win-x64` 与 `BiliMusicDotNet.Desktop/native/win-x64`，构建时链接到输出根目录。
- Android：`libbass.so` 与 `libbass_ssl.so` 复制到 `BiliMusicDotNet.Android/native/android/<abi>`，csproj 以 `AndroidNativeLibrary` + `Abi` 元数据打包；已确认 APK 的 `lib/arm64-v8a`、`lib/x86_64` 中存在这两个库。
- Android HTTPS 必须带 `libbass_ssl.so`。
- 原生库目录已在 `.gitignore` 中忽略，二进制不入库。

## 15. 已知限制

- 多 P 稿件使用 view 返回的顶层 cid（默认分 P），暂不支持选择分 P。
- `HttpFileSource` 依赖服务器支持 `Range`；不支持时退回整文件缓存，内存占用等于文件大小。
- 块缓存上限 12 MB；顺序播放通常只占少量块，随机定位会按 LRU 淘汰。
- 文件回调使用 `StreamSystem.NoBuffer`，读取在 BASS 解码线程上同步执行；单次 Range 请求遇瞬时异常重试一次，仍失败时本次回调返回 EOF，可能表现为提前结束。
- 不支持从中间字节偏移恢复，也没有 seek；流仍存活时暂停/继续正常，流已结束时从头重播当前曲目。
- 循环、音量、随机、跳转、清空队列、移动队列、下一首播放的**接口已声明**，本批是占位实现（见第 16 节），真实行为由播放控制分支实现；倍速不在本批范围。
- 没有内嵌 BASS_AAC 等解码插件；Windows 由系统解码器处理，本机无 `bass_aac.dll` 也能解码 AAC；Android 由 BASS 的 Android Media codecs 处理，未实机验证。
- 播放地址缓存 5 分钟，过期后重新请求；B 站签名地址不可长期保存。
- 真实 B 站音频未在本次受限环境播放（TLS 受限）；真实 BASS 回归使用本地 HTTP WAV/AAC。

## 16. 契约批次新增（并行开发前）

这一节记录"四功能并行开发"的共享契约对播放服务的改动，详情见
[共享契约开发方案](../../plans/音乐四功能-共享契约开发方案.md)。

### 16.1 曲目模型

`MusicTrack` 追加三个带默认值的字段，旧的四参数构造仍然可用：

| 字段 | 语义 |
| --- | --- |
| `Uri? CoverUri` | 封面地址，统一 https；由数据源写入，播放服务解析时顺手回填 |
| `long? OwnerMid` | UP 主 mid；收藏夹回填，搜索侧恒为 `null` |
| `bool IsAvailable` | 是否可播放；合并时**只降不升**（`info && existing`） |

回填位置：`GetViewAsync` 读 `pic` 与 `owner.mid`，`UpsertTrack` 合并进播放列表项。

### 16.2 新增成员

~~~csharp
double Volume { get; }
PlaybackMode Mode { get; }
bool IsShuffleEnabled { get; }
IReadOnlyList<MusicTrack> PlaybackOrder { get; }

Task<bool> SeekAsync(TimeSpan position, CancellationToken cancellationToken = default);
Task<bool> SetVolumeAsync(double volume, CancellationToken cancellationToken = default);
Task SetPlaybackModeAsync(PlaybackMode mode, CancellationToken cancellationToken = default);
Task SetShuffleAsync(bool enabled, CancellationToken cancellationToken = default);
Task<bool> ClearPlaylistAsync(CancellationToken cancellationToken = default);
Task<bool> MoveMusicAsync(string bvid, int newIndex, CancellationToken cancellationToken = default);
Task<bool> QueueNextAsync(string bvid, CancellationToken cancellationToken = default);
~~~

`PlaybackMode` 三值：`Sequential`（播完最后一首就停）、`RepeatAll`、`RepeatOne`。

**本批占位语义**（播放控制分支会全部替换）：

| 成员 | 本批行为 |
| --- | --- |
| `Volume` | 构造时读 `music.defaultVolume`（默认 0.8），运行期不变 |
| `Mode` | 构造时读 `music.mode`，`Changed` 时同步 |
| `IsShuffleEnabled` | 构造时读 `music.shuffle`，`Changed` 时同步 |
| `PlaybackOrder` | 直接返回 `Playlist` |
| `SeekAsync` / `SetVolumeAsync` / `ClearPlaylistAsync` / `MoveMusicAsync` / `QueueNextAsync` | 返回 `false`，不改状态 |
| `SetPlaybackModeAsync` / `SetShuffleAsync` | 什么都不做，返回完成的任务 |

### 16.3 播放状态

`MusicPlaybackState` 增加 `Buffering`：内部状态为 `Playing` 且引擎报告 Stalled 时应返回它。
枚举值本批先合入；Stalled → `Buffering` 的映射由播放控制分支实现。
所有穷举该枚举的消费方都必须显式处理 `Buffering`，switch 不许用 default 兜住。

### 16.4 设置接入

`MusicService` 的 `ISettingsService` 参数**可空且追加在构造参数末尾**（默认 `null`），
现有 5 参位置调用保持可编译。为 `null` 时跳过默认值应用并记一条 debug 日志；
不为 `null` 时构造末尾读入 `music.defaultVolume` / `music.mode` / `music.shuffle`
并订阅 `Changed`（只处理模式与随机；默认音量只在启动时应用一次）。

单一真源仍是 `MusicService`：任何 ViewModel 都不得在启动时应用或回写这三项。
