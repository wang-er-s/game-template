# 框架核心契约（Framework Core Contracts）

## Scope

适用于 `Unity/Assets/Scripts/Game/{Bootstrap,Framework,Persistence,Module,Gameplay,Scene}/` 下所有 ET 组件、业务模块、存档模型及资源/音效/相机调用代码。

## `Game/` 目录职责速查

改动前先确定文件落点，沿用既有目录结构，不新建平级业务目录：

| 目录 | 职责 |
| :--- | :--- |
| `Unity/Assets/Scripts/Game/Bootstrap/` | 启动装配（`Entry`、`PlayerSaveBridge`、`PlayerSessionBootstrap`） |
| `Unity/Assets/Scripts/Game/Configs/` | 静态配置与目录表定义（如 `SampleCatalogConfig.cs`，不承载玩家存档状态） |
| `Unity/Assets/Scripts/Game/Framework/` | 跨玩法基础设施（`ResourcesLoaderComponent`、`PrefabPool`、`SoundComponent`、`CameraMgrComponent`、YIUI 桥接） |
| `Unity/Assets/Scripts/Game/Persistence/` | 单机本地存档核心（`PlayerDataStore`、`PlayerSaveComponent`、`SaveAttributes`、TLV 编解码） |
| `Unity/Assets/Scripts/Game/Module/` | 玩家持久化业务模块（`*Module` + `*ModuleData` + `ModuleDataWatcherComponent`） |
| `Unity/Assets/Scripts/Game/Scene/` | 场景切换、就绪信号与场景级组件装配（`SceneChangeHelper`、`SceneReadyComponent`、`CurrentScenesComponent`、`AfterSceneChanged_*`） |
| `Unity/Assets/Scripts/Game/Gameplay/` | 玩法主控、`Unit`、数值、触发器及按需抽取的纯 C# 规则类 |
| `Unity/Assets/Scripts/Game/YIUIComponent/` | YIUI 面板与弹窗的业务展示逻辑 |
| `Unity/Assets/Scripts/Game/YIUIGen/` | YIUI 自动生成的绑定代码（**只读，严禁手改**） |

## Key Signatures

### 1. ET Entity 生命周期与跨 `await`
```csharp
// 新组件直接实现生命周期接口，不再拆分独立 *System 类
[ComponentOf(typeof(Scene))]
public class ExampleComponent : Entity, IAwake, IUpdate, IDestroy
{
    void IAwake.Awake() { }
    void IUpdate.Update() { }
    void IDestroy.Destroy() { }
}

// 跨 await 存活检查（Unity/Assets/Scripts/Core/Entity/EntityRef.cs；ET0022 同时覆盖 this/self 与裸 Entity/Scene 局部变量及参数）
EntityRef<ExampleComponent> selfRef = this;
EntityRef<Scene> sceneRef = targetScene;
await this.Root().GetComponent<TimerComponent>().WaitAsync(500);
ExampleComponent self = selfRef;
Scene scene = sceneRef;
if (self == null || self.IsDisposed || scene == null || scene.IsDisposed) return;
```

### 2. 单机存档与模块数据观察
- **存档标注**（`Unity/Assets/Scripts/Game/Persistence/SaveAttributes.cs`）：
  - `[SaveDocument(GameModuleEnum module, int maxTag = 0)]`
  - `[SaveObject(int maxTag = 0)]`
  - `[SaveField(int tag)]`（支持基础标量、嵌套 `[SaveObject]` 及集合 `List<int>`、`List<string>`、`Dictionary<string, int>`）
- **关键刷盘**（`PlayerSaveComponent.TryFlushNow()`）：
  - 扣款、发奖、关键进度结算等高价值变更后调用 `PlayerSaveComponent.TryFlushNow()` 立即同步落盘；返回 `false` 时**严禁重复扣款或重复发奖**，保留脏标记交后续自动周期或下一次 `TryFlushNow()` 重试。
- **业务模块与写封装边界**（`Unity/Assets/Scripts/Game/Module/Common/`、`ET0034`）：
  - `[GameModule((int)GameModuleEnum.X, (int)GameModuleSortEnum.UnLock1)]` + `[GetSetDataClass(typeof(XModuleData))]`（`GameModuleSortEnum` 现有枚举值：`Player` / `UnLock1`..`UnLock4` / `DefaultLockSort`；标 `[GetSetDataClass]` 的模块须声明对应的 `*ModuleData` 字段，否则触发 `ET1006`）
  - `public partial class XModule : Entity, IAwake, IModule, IDestroy`
  - `IPlayerDataStore`：`bool TryGetDocumentData<TData>(int moduleId, out TData data)`、`bool IsNew(int moduleId)`、`void MarkDirty(int moduleId)`
  - **写封装（`ET0034`）**：`YIUIComponent/`、`Gameplay/`、`Scene/` 均禁止直接修改 `ModuleData` 字段/属性、`[GetSetDataClass]` 生成属性或持久化集合；所有状态写入必须收敛在 `Module` 自身公开方法内，外部仅调用 `Module` 方法（`Gameplay/` 仍可调用 `PlayerSaveComponent.TryFlushNow()`）。
- **数据变化监听**（`Unity/Assets/Scripts/Game/Module/Common/ModuleDataWatcherComponent.cs`）：
  - `UnRegister AddWatch<T>(int moduleDataType, SceneType sceneType, Action<Scene, ModuleDataChange<T>> handler)`

### 3. 资源、对象池与实体视图
- **`ResourcesLoaderComponent` 与资产落位**（`Root` 与每个 `CurrentScene` 均挂载，随 `Parent` 销毁自动释放句柄）：
  - `ETTask<T> LoadAsset<T>(string location)` / `T LoadAssetSync<T>(string location)`
  - `ETTask<Dictionary<string, T>> LoadAllAssets<T>(string location)`
  - `ETTask LoadScene(string location, LoadSceneMode loadSceneMode)`
  - **加载器与 UI 动态图边界（`ET0037`）**：`Gameplay/` 必须使用 `this.Scene().GetComponent<ResourcesLoaderComponent>()`，严禁在 `Gameplay/` 与 `YIUIComponent/` 中使用 `Root()` 的 `ResourcesLoaderComponent`；UI 动态换图必须使用 `this.SetSpriteAsync(...)` / `this.SetRawImageAsync(...)`（支持可选 `onLoadFinish` 回调），禁止在 `YIUIComponent/` 直接 `LoadAsset<Sprite/Texture>`。
  - **`Res/Prefab/` 目录约定**：`Res/Prefab/<分类>/` 允许同时存放 `.prefab` 及其私有依赖（贴图、材质、网格、Spine 数据等，由 YooAsset 随 Prefab 自动打进包）。
- **场景就绪信号**（`Unity/Assets/Scripts/Game/Scene/SceneReadyComponent.cs`、`CurrentScenesComponent.cs`）：
  - `SceneReadyComponent`：`IsReady`、`IsFailed`、`ETTask<bool> WaitReadyAsync()`、`MarkReady()`、`MarkFailed()`（`IDestroy` 自动以 `false` 唤醒未完成等待者）
  - `CurrentScenesComponent`：`ReadySceneType`、`SceneReadyVersion`、`IsGameReady`（仅 `C_Game` 经 `AfterSceneChanged_Game` 校验就绪且存活时为 `true`）
- **`PrefabPool`**（`SceneChangeHelper.InstallCommonComponents` 自动挂到当前 `Scene`）：
  - `ETTask<GameObject> Allocate(string path)` / `GameObject AllocateSync(string path)`
  - `void Free(GameObject gameObject)` / `void SetCacheData(string path, float delayDestroyTime, int maxCount)`
- **`Unit` & `UnitComponent`**（`Unity/Assets/Scripts/Game/Gameplay/Unit/`）：
  - `Unit : Entity, IAwake, IAwake<UnitInitData>, IDestroy` -> `LoadViewAsync(UnitInitData data)`、`WaitLoaded()`、`DestroyGameObject()`
  - `UnitComponent` -> `Unit Get(long id)`、`void Remove(long id)`

### 4. 音效、多语言、相机、日志与测试辅助
- **音频偏好单真源与 `SoundComponent`**（`Entry.InitClientAsync` 挂于 `Root`）：
  - 偏好流向：`PlayerModule` → `AudioSettingsSyncComponent` → `SoundComponent`（BGM/SFX 静音与音量偏好只存 `PlayerModule`，由 `AudioSettingsSyncComponent` 同步到 `SoundComponent`，**严禁使用 `PlayerPrefs` 双源**）。
  - `ETTask PlayMusicAsync(string location, bool loop = true, float fadeSeconds = 0f)`、`StopMusic(float fadeSeconds = 0f)`、`PauseMusic()`、`ResumeMusic()`
  - `ETTask<int> PlaySoundAsync(string location, float volumeScale = 1f, bool loop = false, Vector3? worldPos = null)`、`StopSound(int playId)`、`StopAllSounds()`、`PauseAllSounds()`、`ResumeAllSounds()`
  - 属性：`MusicVolume`、`SoundVolume`、`MusicMute`、`SoundMute`、`CurrentMusic`
- **多语言单真源、运行时同步与导出入口**（`Unity/Assets/Editor/I2Localization/I2Languages.asset`）：
  - 只允许修改 `Unity/Assets/Editor/I2Localization/I2Languages.asset`（唯一真源），修改后通过 YIUIAutoTool 多语言窗口或 `UII2LocalizationModule.ExportAllCsv(tips: false)` 导出生成 `Unity/Assets/Res/I2Localization/I2_*.csv`（反向导入为 `UII2LocalizationModule.ImportAllCsv(tips: false)`）；**严禁直接手改 `Unity/Assets/Res/I2Localization/I2_*.csv`，严禁手写 C# 翻译字典绕过 I2**。
  - **禁止修改插件默认语言源码（如 `I2LocalizeMgr.cs`）**：存档加载完成后（`PlayerSessionBootstrap.StartAsync`），`LanguageSettingsSyncComponent` 会自动经 `I2LocalizeMgr.Inst.SwitchLanguageAsync(...)` 应用 `PlayerModule.Language`，并监听 `PlayerModule.SetLanguage(...)` 同步切换。
- **`CameraMgrComponent.Instance`**（`Singleton<CameraMgrComponent>`）：
  - `CurCamera`、`ScreenWidth`、`ScreenHeight`、`CameraSize`、`UpdateCameraOrthographicSize()`、`MoveCameraToDefaultPosAndSize(bool tween = true, float tweenTime = 0.3f)`
- **`Log`**（`Unity/Assets/Scripts/Core/World/Module/Log/Log.cs`）：
  - `Log.Debug(string)`、`Log.Info(string)`、`Log.Warning(string)`、`Log.Error(string)`
- **`GameRuntimeTestHost` 公共辅助**（`Unity/Assets/Tests/PlayMode/`）：
  - PlayMode 集成与验收统一复用强类型面板/等待/按钮点击/冷重启快照辅助（如 `FindOpenPanel<T>`、`WaitPanelClosedAsync<T>`、`ClickButton<T>`、`ColdRestartPreservingSaveAsync`）及 teardown 自动运行时错误断言；禁止手写字符串 `FindObjectByName` 猜面板名或拷贝样板。

## Contracts

1. **跨 `await` 存活校验（`ET0022`）**：跨 `await` 后访问 `this`/`self` 或任意裸 `Entity`/`Scene` 局部变量与参数时，必须在 `await` 前保存 `EntityRef<T>`，恢复后解包判空（`entity == null || entity.IsDisposed`）再解引用。
2. **数据监听回收与模块写封装（`ET0034`）**：`ModuleDataWatcherComponent.Instance.AddWatch` 返回的 `UnRegister` 是仅含 `Invoke()` 的 `struct`（无 `Dispose()`），必须在宿主 `IDestroy.Destroy()` 中调用 `Invoke()` 回收；推荐配合 `AutoUnRegisterComponent`（`this.AddUnRegister(unreg)`）自动清理，或使用 `List<UnRegister>` 逐项 `Invoke()` 后 `Clear()`。`YIUIComponent/`、`Gameplay/`、`Scene/` 严禁直接修改 `ModuleData`、生成属性或持久化集合，统一经 `Module` 公开方法变更。
3. **关键刷盘与音频/多语言单真源**：关键发奖/扣款后调用 `PlayerSaveComponent.TryFlushNow()`，失败不重复扣款/发奖且保留脏标记待重试；音频开关/音量只走 `PlayerModule` → `AudioSettingsSyncComponent` → `SoundComponent`（禁 `PlayerPrefs` 双源）；多语言只改 `I2Languages.asset` 后导出 `I2_*.csv`（禁手改 CSV 或手写 C# 翻译字典），语言切换走 `PlayerModule.SetLanguage(...)` / `LanguageSettingsSyncComponent`（禁改 `I2LocalizeMgr.cs` 插件默认语言）。
4. **资源归属与对象池归还（`ET0037`）**：`Gameplay/` 场景级资源必须经 `this.Scene().GetComponent<ResourcesLoaderComponent>()` 加载（禁在 `Gameplay/` 与 `YIUIComponent/` 使用 `Root()` 加载器）；UI 动态图必须走 `SetSpriteAsync` / `SetRawImageAsync`（支持 `onLoadFinish`）；`Res/Prefab/<分类>/` 可放 `.prefab` 及私有依赖；通过 `PrefabPool.Allocate*` 申请的实例必须通过 `PrefabPool.Free` 成对归还。
5. **日志节制**：统一使用 `Log.*`（`Log.Debug` 仅在 `DEBUG` 生效），不留调试垃圾日志。

> 其余 ET 分析器、存档生成与业务层 API 边界由自动门禁检查，触发与执行见根目录 `AGENTS.md`。

## Wrong vs Correct

- **Wrong**: 在 `await loader.LoadAsset<GameObject>(path)` 后直接解引用 `this` 或裸 `Entity`/`Scene` 局部；在 `Gameplay/` 或 `YIUIComponent/` 中使用 `Root().GetComponent<ResourcesLoaderComponent>()` 或直接改 `ModuleData`；修改 `I2LocalizeMgr.cs` 默认语言；`AddWatch` 返回的 `UnRegister` 从未 `Invoke()`；`PrefabPool.Allocate` 未成对 `Free`；用 `PlayerPrefs` 另存静音开关，或手改 `I2_*.csv` / 手写 C# 翻译表。
- **Correct**: `await` 前对 `this` 与裸 `Entity`/`Scene` 均捕获 `EntityRef<T>` 并在恢复后检查 `entity == null || entity.IsDisposed`；通过 `AutoUnRegisterComponent` 或 `IDestroy.Destroy()` 调用 `UnRegister.Invoke()`；外部只调 `Module` 公开方法改状态；`Gameplay/` 走 `this.Scene().GetComponent<ResourcesLoaderComponent>()`，UI 动态图走 `SetSpriteAsync`/`SetRawImageAsync`，池化实例成对 `PrefabPool.Free`；音频走 `AudioSettingsSyncComponent`，多语言只改 `I2Languages.asset` 导出并经 `PlayerModule.SetLanguage(...)` / `LanguageSettingsSyncComponent` 同步。
