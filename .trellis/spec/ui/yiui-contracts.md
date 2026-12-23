# YIUI 规范契约（YIUI Contracts）

## Scope

适用于 `Unity/Assets/Scripts/Game/YIUIComponent/`、`Unity/Assets/Scripts/Game/YIUIGen/` 及所有 YIUI Prefab 资产。

## Key Signatures

### 1. 生成侧与业务侧拆分
- **生成侧（只读）**：`Unity/Assets/Scripts/Game/YIUIGen/<Pkg>/UI<Name>ComponentGen.cs`
  - 定义 `PkgName`、`ResName`、`[YIUI(...)]`、`UIBase`、`UIWindow`、`UIPanel`、`UIBind` 及绑定字段（`u_Com*`、`u_Data*`、`u_Event*`），实现 `IAwake`、`IYIUIBind`。
- **业务侧（可编辑）**：`Unity/Assets/Scripts/Game/YIUIComponent/<Pkg>/UI<Name>Component.cs`
  ```csharp
  public partial class UIExamplePanelComponent : Entity, IYIUIInitialize, IYIUIOpen, IDestroy
  {
      void IYIUIInitialize.Init() { }
      async ETTask<bool> IYIUIOpen.OnOpen() { await ETTask.CompletedTask; return true; }
      void IDestroy.Destroy() { }
  }
  ```
  按需叠加实现：`IYIUIOpen<T1>`、`IYIUIOpenTween`、`IYIUICloseTween`、`IYIUIEvent<TEvent>`、`IUpdate`。

### 2. 面板与通用弹窗操作
- **打开面板**（通过当前 `Scene` 的 `YIUIRootComponent`）：
  - `await scene.GetComponent<YIUIRootComponent>().OpenPanelAsync<UIExamplePanelComponent>()`
  - 带参：`await scene.GetComponent<YIUIRootComponent>().OpenPanelAsync<UIExamplePanelComponent, TParam>(param)`
- **关闭面板**：`this.UIPanel.Close()`（或异步关闭视图 `await viewComponent.CloseAsync(tween)`）。
- **关闭通用 Tips 视图**（`Unity/Assets/Scripts/Game/YIUIComponent/Tips/TipsHelper.cs`）：
  - `await TipsHelper.CloseTipsView(this, tween: true)` / `TipsHelper.CloseTipsViewSync(this)`（派发 `EventPutTipsView` 回收到 `UITipsPanelComponent` 对象池）。
- **订阅模块数据**：
  - `UnRegister unreg = ModuleDataWatcherComponent.Instance.AddWatch<T>(eventId, sceneType, handler)`

### 3. 动态换图、动画追踪与数据监听标准用法
- **动态换图（随面板销毁自动释放 + 同目标防串图）**：
  ```csharp
  await this.SetSpriteAsync(this.img_Icon, assetPath, onLoadFinish: img => img.SetNativeSize());
  // RawImage 同理：await this.SetRawImageAsync(this.raw_Banner, assetPath, onLoadFinish: raw => raw.SetNativeSize());
  // 循环列表复用项可传校验回调：await this.SetSpriteAsync(this.img_Icon, assetPath, () => this.currentIconPath);
  ```
- **动画追踪与一键停止（`TrackBy` + `KillTrackedTweens`）**：
  ```csharp
  this.img_Icon.transform.DOScale(1.1f, 0.2f).TrackBy(this);
  this.img_Icon.DOFade(0f, 0.2f).TrackBy(this);
  // 关闭/隐藏或重播前一键停止（面板 Dispose 时也会按原 InstanceId 自动清理）：
  this.KillTrackedTweens();
  ```
- **模块数据监听（随面板销毁自动解绑）**：
  ```csharp
  this.AddUnRegister(ModuleDataWatcherComponent.Instance.AddWatch<string>(
      ModuleDataEvents.PlayerModule_Name,
      SceneType.All,
      (scene, change) => this.OnNameChanged(change.NewValue)));
  ```
- **拖拽坐标换算与指针事件转发（`UIDragHelper` + `UIPointerRelay`）**：
  - `UIDragHelper.GetLocalPoint`：按 Canvas 相机模式将屏幕/指针坐标换算为目标 `RectTransform` 本地坐标，避免手写 `RectTransformUtility` 遗漏 `Overlay`/`Camera` 分支。
  - `UIDragHelper.Contains`：判定屏幕/指针坐标是否命中目标 `RectTransform` 区域（用于拖放目标检测）。
  - `UIPointerRelay`：挂在需要响应 Down/Up/Click/Drag/Enter/Exit 的 UI 节点上，将 Unity `IPointer*`/`IDrag*` 事件转发给 `YIUIComponent/`（ET Entity），不在业务层新建 `MonoBehaviour`；关闭或 `IDestroy.Destroy()` 时须清除回调防悬挂。

### 4. Prefab 自动收集规则、一键生成与拆包转 YIUI
- **自动收集前缀（不区分大小写，且节点无 `UIMark`）**：`txt*`（`Text` / `TextMeshProUGUI`）、`img*`（`Image`）、`trans*`（`RectTransform` / `Transform`）、`go*`（`GameObject`）。
- **自动收集组件类型（无视前缀，只要挂了就按节点名首字母小写收集，节点名须唯一）**：`Button`、`LoopScrollRect`、`InputField`、`TMP_InputField`、`Toggle`、`Dropdown`、`Slider`。
- **忽略收集**：不需要绑定的装饰节点挂 `UIMark`（`IgnoreSelf` / `IgnoreChild`），或调用 `YIUIEditorBuilder.MarkUnboundNodesIgnored(root, keepBound)`。
- **一键建板与生成代码公开 API（`YIUIEditorBuilder`）**：统一使用 `ConfigurePanel`、`MarkUnboundNodesIgnored`、`RefreshBindings`、`SplitPanelSource(source, tips: false)`、`GenerateCode(cde, refreshAssetDatabase, tips: false)`，**严禁反射调用 YIUI 私有方法**。
- **拆包提取 Prefab 转 YIUI 面板**：调用 `YIUIEditorBuilder.ConvertExtractedPrefabToPanel(extractedPrefabPath, pkgName, panelName, layer, moveDependencies, generateCode, includeBlockBg)`（详参全局 `game-rebuild` skill 的 `references/ui-prefab-extract.md`）；转正后把需要交互的按钮/文本/动态图节点接入 `UIBindComponentTable` 并重调 `RefreshBindings` + `GenerateCode` 生成强类型字段，**禁止把整张面板的 UI 控件全塞进 `PrefabRefCollector` 绕过 YIUI 绑定**（`PrefabRefCollector` 仅保留给场景 Prefab 或极少数非 UI 挂点）。

## Contracts

1. **严禁手改 `YIUIGen/`**：`Unity/Assets/Scripts/Game/YIUIGen/` 下所有 `*Gen.cs` 均由 YIUI 工具生成。新增或修改节点、组件引用、绑定数据或事件时，必须修改对应 Prefab 并重新通过 YIUI 生成，避免下次生成覆盖手工改动。
2. **职责与资源加载边界清晰（`ET0034` / `ET0037`）**：`YIUIComponent/` 仅负责展示刷新、动效表现与把用户输入转交给 `Module` 公开方法或玩法控制器；不直接写 `ModuleData`、不持有玩法核心真相状态、不绕过 `ResourcesLoaderComponent` 或 `SoundComponent`；**禁止在 `YIUIComponent/` 使用 `Root()` 的 `ResourcesLoaderComponent`，也禁止直接 `LoadAsset<Sprite/Texture>`**（动态图一律走 `SetSpriteAsync` / `SetRawImageAsync`）。
3. **打开/关闭/销毁完整清理**：
   - `ModuleDataWatcherComponent` 返回的 `UnRegister`（仅含 `Invoke()` 的 `struct`）必须持有并在关闭或 `IDestroy.Destroy()` 时调用 `Invoke()`（推荐配合 `AutoUnRegisterComponent` 或 `List<UnRegister>` 逐项 `Invoke()` 后 `Clear()`）。
   - 面板内的 DOTween 动画、`UIPointerRelay` 回调、自定义缓存池（如 `UITipsPanelComponent._AllPool`）、`TimerComponent` 计时器必须在关闭或 `IDestroy.Destroy()` 时终止与释放。
   - UI 内跨 `await` 操作（例如等待动画或异步加载图标）必须使用 `EntityRef<T>` 检查面板是否仍存活且未被关闭/销毁。
4. **YIUI 事件遵循框架约定**：需要跨视图通信时，定义轻量事件 `struct` 并通过 `IYIUIEvent<TEvent>` + 对应 `YIUIEventSystem<TComponent, TEvent>` 处理（参见 `UITipsPanelComponent`、`UIRedDotPanelComponent`）。

## Wrong vs Correct

- **Wrong**: 手动在 `YIUIGen/XxxComponentGen.cs` 里加按钮引用；把整张面板 UI 控件全塞进 `PrefabRefCollector` 绕过 YIUI 绑定；在 `YIUIComponent/` 里用 `Root().GetComponent<ResourcesLoaderComponent>()` 或直接 `LoadAsset<Sprite>`；在代码里 `new GameObject().AddComponent<Canvas>()` 拼临时提示框；或在 `OnOpen` 里调用 `AddWatch` 却从未 `Invoke()` 返回的 `UnRegister`。
- **Correct**: 在 YIUI Prefab 添加绑定（或经 `YIUIEditorBuilder.RefreshBindings` + `GenerateCode`）重新生成 `YIUIGen/`，动态图走 `SetSpriteAsync` / `SetRawImageAsync`，在 `YIUIComponent/` 编写展示与交互，通过 `AutoUnRegisterComponent` 或 `List<UnRegister>` 持有 `UnRegister` 并在关闭/`IDestroy.Destroy()` 中逐项 `Invoke()` 后 `Clear()`。
