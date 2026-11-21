# MusicProbe —— 音乐服务真机验证探针

单元测试证明"按假响应能跑对"；本探针回答另一个问题：**真实 BASS + 真实 HTTP 音频是否真能播放、播完和切歌**。
它既跑 B 站曲目的载入/暂停/切歌/替换，也默认执行一段本地短曲的自然结束断言。

默认曲目：`BV1aJaz6yEgq`、`BV1cupJ6EEff`。

## 怎么跑

~~~powershell
# 首次：下载并部署 BASS 原生库
pwsh -File tools/fetch-bass.ps1

# 离线自检：假 HTTP + 假引擎，不联网、不需要 bass.dll
dotnet run --project tools/MusicProbe -- --offline

# 真机播放
dotnet run --project tools/MusicProbe -- --seconds 5

# 诊断本地文件（默认也会跑真实 BASS 短曲自然结束）
dotnet run --project tools/MusicProbe -- --diagnose --url http://127.0.0.1:8765/tone.m4s

# 等待当前曲目自然播完并自动切歌
dotnet run --project tools/MusicProbe -- --wait-end --timeout 600
~~~

真机模式需要 `bass.dll` 与可访问 B 站/CDN 的网络；`--diagnose` 使用 BASS 的**无声音设备**，
不要求声卡。无网络时可以用本地 HTTP 服务提供 WAV 或分片 MP4，验证解码与结束回调。

## 选项

| 选项 | 作用 |
| --- | --- |
| `--offline` | 离线自检：用假响应与假引擎跑编排 |
| `--diagnose` | 建流诊断（NoBuffer/Buffer 对照）+ 默认短曲自然结束断言 |
| `--bv <BV>` | 指定曲目，可重复；默认两首 |
| `--seconds <秒>` | 观察播放进度的时长，默认 6 |
| `--timeout <秒>` | 非等待流程的总超时，默认 120 |
| `--proxy <地址>` | 显式代理；API、音频 HTTP 下载与 BASS 共用 |
| `--wait-end` | 等待当前曲目自然播完；预算自动扩展，见下 |
| `--url <地址>` | 诊断模式直接使用该地址，跳过 B 站解析 |
| `--verbose` | 打印服务内部日志 |
| `-h, --help` | 帮助 |

### `--wait-end` 的超时预算

进入等待时预算取 `max(--timeout, service.Duration + 15 秒)`，不会因为默认 120 秒短于 275 秒的曲目而提前误报。
不知道时长（`Duration == 0`）时退回 `--timeout`。等待超时会打印"等待自然播完超时"并以退出码 1 结束，而不是报基础设施失败。

### `--proxy` 在 diagnose 下的行为

`--proxy` 同时传给 B 站 API 客户端、`HttpFileSource` 的音频下载客户端和 BASS。
因此 `--diagnose --url ... --proxy http://127.0.0.1:9` 会因连不上代理而三条建流全部 FAIL，退出码 1；
不加代理时同一地址可以 PASS。

## 退出码

| 码 | 含义 |
| --- | --- |
| 0 | 全部断言通过 |
| 1 | 有断言失败（含 `--diagnose` 任一 FAIL、`--wait-end` 超时） |
| 2 | 基础设施失败（原生库/网络/声卡/取消） |
| 64 | 参数用法错误 |

## 断言清单（真机）

| # | 断言 | 失败通常意味着 |
| --- | --- | --- |
| 0 | 本地两秒短曲触发 `PlaybackEnded` | 结束同步回调参数、同步器注册或 BASS 解码异常（P0） |
| 1 | 列表顺序与输入一致 | 插入逻辑或重复 BV 处理有问题 |
| 2 | 自动播放第一首 | 地址解析或 BASS 建流失败 |
| 3 | 状态进入 Playing | `Bass.Init`、声卡或解码失败 |
| 4 | 播放位置在推进 | 流卡住、CDN 拒绝或缓冲异常 |
| 5 | 下一首/上一首/暂停/继续成功 | 播放控制或引擎状态错误 |
| 6 | 指定曲下一首分支移动正确 | `PlayPlaylistMusic` 顺序错误 |
| 7 | 删除当前曲目被拒绝 | 保护逻辑回归 |
| 8 | 整表替换/空列表状态正确 | `ReplacePlaylistAsync` 回归 |
| 9 | `--wait-end` 后切歌或停止 | 真实播放未触发结束事件或自动切歌失败 |

离线自检额外覆盖自然播完自动切歌、预取、删除保护与空表替换，共 25 项断言。

## 为什么用 FileProcedures

`playurl` 的 DASH 音频是分片 `m4s`。早期实测 BASS 的 `BASS_StreamCreateURL` 对这类直链返回 `FileFormat`；
改用 `Bass.CreateStream(StreamSystem.NoBuffer, ..., FileProcedures)` 后可以正常解析，因为 BASS 会调用 `Seek`。

服务用 `HttpFileSource` 把 HTTP Range 请求包装成可定位文件：512 KB 一块、12 MB 缓存、支持 HEAD 长度探测，
单次 Range 请求遇瞬时异常重试一次。

`--diagnose` 会对同一地址分别尝试 `NoBuffer + Default`、`NoBuffer + Prescan` 与 `Buffer + Default`。
**Buffer 的结论不再写死为 FAIL**：本地回环测试（服务器忽略 Range、返回 200 整文件）中三种组合都能建流并通过短曲自然结束；
真实 B 站 m4s 的 Buffer 对照需要在有 TLS 网络的机器上重跑 `--diagnose`（不带 `--url`）后更新，本环境 TLS 受限未完成。

分片 MP4 的 `ChannelGetLength(Bytes)` 在未播放到结尾时可能返回 `-1`，探针会显示"时长未知"而不是换算成错误的秒数。

## 原生库

- Windows：`native/win-x64/bass.dll`，构建时复制到输出根目录。
- Windows 解码 AAC 由系统解码器（Media Foundation）处理；本机部署中只有 `bass.dll`、没有 `bass_aac.dll`，本地 AAC 分片可正常建流。
- Android：由仓库根脚本复制四个 ABI 的 `libbass.so` 与 `libbass_ssl.so`；BASS 使用 Android Media codecs 解码 AAC，未实机验证。
- 原生库目录被 `.gitignore` 忽略，不提交二进制。
