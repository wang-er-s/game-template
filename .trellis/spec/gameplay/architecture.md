# 玩法架构契约（Gameplay Architecture）

## Scope

适用于 `Unity/Assets/Scripts/Game/Gameplay/` 与 `Unity/Assets/Scripts/Game/Scene/` 下的玩法主控制器、场景切换流程、状态流转、局内异步回调及纯规则逻辑。

## Key Signatures

- **场景切换入口**（`Unity/Assets/Scripts/Game/Scene/SceneChangeHelper.cs`）：
  ```csharp
  public static async ETTask SceneChangeTo(Scene root, SceneType sceneType, object data = null)
  ```
  切场景会先清空 `CurrentScenesComponent.ReadySceneType = SceneType.None` 并 `Dispose()` 旧 `CurrentScenesComponent.Scene`，创建新 `Scene` 并挂载通用组件：`SceneReadyComponent`、`YIUIRootComponent`、`ResourcesLoaderComponent`、`PrefabPool`。仅当对应初始化钩子返回 `true` 且该 `Scene` 未销毁且仍为当前场景时，才标记 `SceneReadyComponent.MarkReady()` 并更新 `CurrentScenesComponent.ReadySceneType` 与 `SceneReadyVersion`；否则标记 `MarkFailed()`。
- **场景初始化钩子**：
  - `AfterSceneChanged_Launch.InitializeAsync(Scene scene)`（执行 `PlayerSessionBootstrap.StartAsync(scene)`，完成后切入 `SceneType.C_Main`）
  - `AfterSceneChanged_Main.InitializeAsync(Scene scene)`（校验 `PlayerSaveComponent.IsReady` 后等待一帧并切入 `SceneType.C_Game`，过渡场景不提前标就绪）
  - `AfterSceneChanged_Game.InitializeAsync(Scene scene)`（校验 `Root`、`PlayerSaveComponent.IsReady`、`YIUIRootComponent`、`ResourcesLoaderComponent` 就绪后返回 `true`，触发 `CurrentScenesComponent.IsGameReady == true`）
- **场景就绪信号**：
  - `SceneReadyComponent`（挂于每个当前 `Scene`）：提供 `IsReady`、`IsFailed`、`WaitReadyAsync()`（多等待者，`MarkReady` 返 `true`，`MarkFailed` 或 `Dispose` 返 `false` 不挂死）。
  - `CurrentScenesComponent.IsGameReady`：`ReadySceneType == SceneType.C_Game` 且当前 `Scene` 存活且为 `C_Game` 时为 `true`（启动/PlayMode 测试唯一就绪判据）。
- **场景实体容器**：`scene.AddComponent<UnitComponent>()` + `unitComponent.AddChild<Unit, UnitInitData>(initData)`。

## Contracts

### 1. 主控制器装配与职责边界
- 每个玩法在其 `Scene` 下挂载单一主控制器组件（如 `XxxGameplayComponent : Entity, IAwake, IUpdate, IDestroy`），负责该玩法子组件装配、局内节奏调度与统一清理。
- 业务模块（`Module/`）归属于 `Root`，保存跨局持久化数据；玩法主控、临时实体（`Unit`）、场景对象池归属于当前 `Scene`，切场景时随 `Scene.Dispose()` 完整释放。
- 主控制器 `IDestroy.Destroy()` 必须清理自建计时器（`TimerComponent.Remove`）、反注册 `ModuleDataWatcherComponent` 监听与触发器订阅，禁止遗留引用指向已释放场景。

### 2. 单一状态枚举 + `ChangeState` 取代互斥 `bool` 漂移
- 玩法主流程必须用单一阶段枚举表达（例如 `Ready` / `Playing` / `Paused` / `Settling` / `Ended`），所有阶段切换统一经过 `ChangeState(nextState)`，在方法内校验合法跃迁并执行退出/进入动作。
- 严禁用多个并列 `bool`（如 `isStarted`、`isPaused`、`isSettling`、`isGameOver`）组合判断当前状态，避免出现矛盾状态组合与漏重置。

### 3. 重开与切场景时丢弃过期异步回调
- 局内所有跨 `await` 逻辑（延时动画、波次刷怪、异步加载 `Unit` 视图、结算倒计时）必须同时做两层防漂移校验：
  1. `await` 前保存 `EntityRef<T>`，恢复后校验 `self != null && !self.IsDisposed`（防切场景后操作已释放实体）。
  2. 控制器维护单调递增的局次代号 `private int sessionVersion;`；每次重开（`Restart`）或 `Destroy` 时 `this.sessionVersion++`，异步方法在 `await` 前捕获 `int version = this.sessionVersion;`，恢复后校验 `self.sessionVersion == version`，不一致则立即静默返回。
- 若异步加载产生了尚未绑定的 `GameObject`，过期时必须归还 `PrefabPool.Free` 或销毁（参见 `Unit.cs` 的 `ReleaseUnboundGo` 模式）。

### 4. 务实开发与测试约定
- 默认直接按 ET/Unity 既有结构（`Gameplay/`、`Module/`、`YIUIComponent/`、`Scene/`）开发，**不强拆**额外包装层或教条式分层。
- 仅当纯规则或数值计算复杂（例如网格判定、抽卡保底、战斗公式、状态推演）且自然可脱离 Unity 时，按需抽取无 `UnityEngine` 依赖的纯 C# 逻辑类，方便离线快速验证。

## Wrong vs Correct

- **Wrong**:
  ```csharp
  private bool isPlaying, isPaused, isEnded;
  private async ETTask DelayFinishAsync()
  {
      await this.Root().GetComponent<TimerComponent>().WaitAsync(1500);
      this.isEnded = true; // 玩家 1 秒内重开或切场景后，旧回调把新一局直接结束
  }
  ```
- **Correct**:
  ```csharp
  private PlayState state;
  private int sessionVersion;

  private async ETTask DelayFinishAsync()
  {
      EntityRef<XxxGameplayComponent> selfRef = this;
      int version = this.sessionVersion;
      await this.Root().GetComponent<TimerComponent>().WaitAsync(1500);
      XxxGameplayComponent self = selfRef;
      if (self == null || self.IsDisposed || self.sessionVersion != version) return;
      self.ChangeState(PlayState.Ended);
  }
  ```
