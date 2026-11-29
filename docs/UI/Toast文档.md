# Toast 文档

> 一次性反馈统一走 `IToastService`，任何线程可调；桌面用 SukiUI 的 Toast，
> 安卓用 CherylUI 主题下自绘的宿主。业务代码不碰具体 UI 库。

---

## 1. 技术栈

| 关注点 | 选型 | 说明 |
| --- | --- | --- |
| 接口 | `Abstracts/IToastService.cs` | `Show(message, kind)`，四类语义 |
| 桌面实现 | `Services/SukiToastService.cs` | `SukiToastManager` + `SukiToastHost` |
| 桌面宿主 | `Controls/ToastHost.axaml(.cs)` | 挂在窗口根 Grid 最后一个子元素 |
| 安卓实现 | `Services/CherylToastService.cs` | `IUiDispatcher.Post` 后调自绘宿主 |
| 安卓宿主 | `Controls/Toast/CherylToastPresenter.cs` | `Border` 自绘，3 秒自动消失，不参与命中测试 |
| 注册分流 | `DependencyInjection/ServiceCollectionExtensions.cs`（`#if ANDROID`） | 桌面 / 安卓各一处 |

---

## 2. 提交与测试

| 提交 | 内容 |
| --- | --- |
| `feat(contracts): 新增 Toast 服务与桌面宿主` | 接口、Suki 实现、桌面宿主、DI 分流、假 Toast |
| `test(contracts): 覆盖 Toast 服务` | `ToastServiceTests`（桌面路径） |
| `feat(contracts): 新增安卓 Toast 宿主` | Cheryl 实现与宿主、安卓主视图根换 Grid |
| `test(contracts): 覆盖安卓 Toast 路径` | `ToastServiceTests.安卓Toast也经Post转投` |

### 测试用例

| 子功能 | 测试用例 |
| --- | --- |
| 四种 kind 映射通知类型 | `四种提示类型映射到正确的通知类型` |
| 四种 kind 映射标题 | `四种提示类型映射到正确标题` |
| 线程转投与文案透传 | `Show经Post转投UI线程并透传文案` |
| 管理器异常不冒泡 | `Manager异常不冒泡到业务` |
| 安卓路径也经 Post | `安卓Toast也经Post转投` |

---

## 3. API

~~~csharp
public enum ToastKind { Info, Success, Warning, Error }

public interface IToastService
{
    /// <summary>任何线程可调；实现内部会转投 UI 线程。</summary>
    void Show(string message, ToastKind kind = ToastKind.Info);
}
~~~

| 约定 | 内容 |
| --- | --- |
| 线程 | 任何线程可调；**不要**自己先 `Post` 再调 `Show` |
| 标题 | Info →「提示」、Success →「完成」、Warning →「注意」、Error →「出错了」 |
| 层级 | 桌面 Toast 层是窗口根 Grid 最后一个子元素；安卓在最上层，均 `IsHitTestVisible="False"` |
| 生命周期 | 桌面由 SukiUI 管理；安卓 3 秒自动收起 |
| 文案统一 | 列表"播放全部"完成提示 **「已替换待播放列表」**；下一首播放提示 **「已加入下一首」** |
| 错误 | 页面级错误不进 Toast，走内联提示 + 重试按钮 |

---

## 4. 最小使用示例

~~~csharp
// 任何线程
_toast.Show("已加入下一首", ToastKind.Success);
_toast.Show("先登录 B 站账号", ToastKind.Warning);
~~~

---

## 5. 排错

| 现象 | 先查这里 |
| --- | --- |
| 桌面不弹 | `DesktopMainWindow` 根 Grid 是否有 `ToastHost`；`SukiToastService.Manager` 是否绑到宿主 |
| 安卓不弹 | `AndroidMainView` 是否把 `CherylToastPresenter` 挂到 Toast 层并 `Attach` |
| 弹窗挡住点击 | Toast 层是否设了 `IsHitTestVisible="False"` |
| 后台线程崩 | 实现是否先在 `IUiDispatcher.Post` 里再碰 UI 对象 |
