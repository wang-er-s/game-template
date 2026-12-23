# 休闲游戏目录与职责落位指南（Casual Game Layout Guide）

> 面向 AI 写代码前的快速归属判断：先定「东西放哪」，再按需查阅 `core-contracts.md`、`architecture.md`、`yiui-contracts.md` 中的具体契约；硬性越界已由 `Share.Analyzer` 与测试门禁拦截，本文不重复罗列规则编号或接口签名。

## 四句判断口诀

- **关掉界面还应该继续的事情**（局内计时、模式流转、胜负结算）→ `Gameplay`
- **退出游戏重开还要记住的数据**（跨天进度、货币、背包、发奖扣钱）→ `Module`
- **只负责玩家看到什么、点了什么**（展示、动画、弹窗表现、输入回传）→ `YIUIComponent`
- **换一个完全不同的游戏也能原样复用**（通用加载/音效/相机/纯输入转发）→ 才放 `Framework`

## 什么东西放哪

> 下表 `Game/` 指 `Unity/Assets/Scripts/Game/`，`Res/`、`Editor/`、`Tests/` 相对 `Unity/Assets/`（离线纯 C# 测试在仓库根 `Tests/PlayerDataStore.Tests/`）。

| 要做什么 | 放在哪 | 常见放错的坑 |
| :--- | :--- | :--- |
| 启动装配、全局服务初始化 | `Game/Bootstrap/` | 把具体游戏开局流程塞进 `Entry` |
| 进入场景、挂载玩法主控、开首屏 | `Game/Scene/`（如 `AfterSceneChanged_Game`） | 在场景初始化钩子里写整套玩法逻辑 |
| 核心玩法主控、开局/重开、多模式路由、胜负结算 | `Game/Gameplay/<游戏名>/` | 让 UI 面板充当主控，或面板之间互相调用切换模式 |
| 子玩法 / 小游戏局内状态 | `Game/Gameplay/<游戏名>/<子玩法>/` | 所有子玩法状态全塞进一个巨型 Controller |
| 计分公式、概率抽选、棋盘/消除判定 | `Game/Gameplay/<游戏名>/` 下的纯 C# 规则类（复杂且无 Unity 依赖时可建独立 `noEngineReferences: true` `.asmdef`） | 把数值公式和抽卡判定写在按钮点击回调里，或将 `*Rules.cs` 借道塞进 `Game/Module/` |
| 跨局进度、每日刷新、货币、发奖扣钱 | `Game/Module/<业务名>/`（同步在 `GameModuleEnum` 登记并更新 `EnumFreezeTests`；`YIUIComponent/` 与 `Gameplay/` 仅可调用 Module 自身声明的公开方法修改状态） | 在 `YIUIComponent/` 或 `Gameplay/` 里直接写 `*ModuleData` 字段/生成属性/集合，或把 `*Rules.cs` / `*Catalog*.cs` 放进 `Game/Module/` |
| 存档持久化数据结构 | 对应模块的 `*ModuleData.cs` | 把具体游戏业务字段塞进 `Game/Persistence/` |
| UI 面板、列表项、动画、显示刷新 | `Game/YIUIComponent/<包名>/`（绑定代码由 YIUI 自动生成到 `Game/YIUIGen/`） | 面板持有决定胜负的唯一真相状态，或手改 `YIUIGen/` |
| 拖拽、点击转发、节点引用桥接 | 指针/拖拽统一用 `UIPointerRelay` + `UIDragHelper`（`GetLocalPoint`/`Contains`）；少量静态节点引用用 `PrefabRefCollector`；真正去业务化的通用 Unity 桥接才放 `Game/Framework/UI/` | 把带具体游戏枚举/半径常量的脚本塞进公共 `Framework/`，或在业务层新建 `MonoBehaviour` |
| 静态数值表、关卡/商品配置 | 静态配置/目录表代码放 `Game/Configs/`（参考 `Game/Configs/SampleCatalogConfig.cs`）；静态数据资产放 `Res/Config/`；纯玩法规则放 `Game/Gameplay/<游戏名>/`（或独立 `noEngineReferences: true` `.asmdef`） | 把静态配置当玩家存档、把 `*Rules.cs` / `*Catalog*.cs` 放进 `Game/Module/`，或把配置常量散落硬编码在 UI 里 |
| 多语言文本 | **唯一真源为 `Unity/Assets/Editor/I2Localization/I2Languages.asset`**，改后经 YIUIAutoTool 多语言窗口或 `UII2LocalizationModule.ExportAllCsv(tips: false)` 导出生成 `Unity/Assets/Res/I2Localization/I2_*.csv`；代码层统一传文本键 | 直接手改 `Unity/Assets/Res/I2Localization/I2_*.csv`，或手写 C# 翻译字典 / `if (lang == ...)` 绕过 I2 |
| 场景文件 | `Res/Scenes/`（`CollectScene` + `PackSeparately`） | 把玩法场景散落到 `Res/` 根目录或未配置收集的目录 |
| UI Prefab、图集、仅本界面使用的贴图 | `Res/YIUI/<包名>/Prefabs/` 放正式 UI Prefab；`Source/` 与 `Sprites/` 随 Prefab 依赖自动进包，不直接收集 | 同一张图在 `Res/YIUI/` 和 `Res/LoadAssets/UI/` 复制两份 |
| 角色、场景物件、对象池/特效/Spine Prefab | `Res/Prefab/<分类>/`（如 `Prefab/Unit/`、`Prefab/Effects/`、`Prefab/Spine/`；`CollectPrefab` + `PackDirectory`）。**同目录可同时放 `.prefab` 及这些 Prefab 私有依赖的贴图、材质、网格、Spine 数据等资源**（YooAsset 仅暴露 `.prefab` 为可寻址入口，同目录私有依赖随 Prefab 自动打进包，无需也不应搬去 `LoadAssets/`） | 把仅被 Prefab 引用的贴图/材质/网格/Spine 原始文件搬进 `LoadAssets/` |
| 动态按名加载的散图（图标、商品、背景等） | `Res/LoadAssets/UI/<分类>/`（如 `LoadAssets/UI/Common/`），运行时经 `SetSpriteAsync` 加载 | 把动态散图放进未收集目录，或把几百张动态贴图塞进 Prefab RefHolder / `PrefabRefCollector` 拖垮内存与加载 |
| 音效、背景音乐 | `Res/LoadAssets/Audio/`，统一经 `SoundComponent` 播放 | 在 `Game/Module/` 存档模块里直接控制声音播放，或新建未收集的 `Res/Audio/` |
| 其他动态按名加载的运行时资产 | `Res/LoadAssets/<分类>/`（`CollectAll` + `PackDirectory`） | 随意新建顶层 `Res/<游戏名>/` 并手改收集器配置 |
| 建界面、批量处理资产的编辑器工具 | `Editor/<项目名>/Builders/`（优先复用 `YIUIEditorBuilder`） | 散落在 `Editor/` 根目录，或每张票复制反射建板脚本 |
| 自动走查、截图与验收证据 | 走查用例放 `Tests/PlayMode/` 配合 `GameRuntimeTestHost`，由 `WalkthroughEvidenceRunner` 驱动，证据落本地 `.agents/rebuild/rebuild-evidence/`（不入 Git） | 往正式 `Editor/` 提交一堆一次性 `Walkthrough.cs` 或把走查塞进正式玩法 |
| 自动化测试分层 | 纯规则放离线 `Tests/`；资产完整性放 `Tests/EditMode/`；真启动/UI/资源链放 `Tests/PlayMode/` | 把纯公式算账塞进 PlayMode 冒充集成，或直读磁盘 `Res/` JSON |
| 强制中奖、跳过倒计时、模拟断网 | 放测试工程或 Editor 工具；确需留运行时入口必须用 `#if UNITY_EDITOR \|\| UNITY_INCLUDE_TESTS` 隔离 | 测试作弊开关直接编进正式 Player 包 |

## 顶层目录固定白名单

- `Unity/Assets/Scripts/Game/`：`Bootstrap`、`Configs`、`Framework`、`Gameplay`、`Module`、`Persistence`、`Scene`、`YIUIComponent`、`YIUIGen`（纯 C# 规则 `.asmdef` 放 `Game/Gameplay/<玩法名>/` 下，禁止在 `Game/` 根新建平级目录）。
- `Unity/Assets/Res/`：`AotDlls`、`Code`、`Config`、`Fonts`、`I2Localization`、`LoadAssets`、`Prefab`、`RedDot`、`Scenes`、`Shaders`、`YIUI`（禁止在 `Res/` 根随意新建平级目录）。

## 资源目录与 YooAsset 固定收集器

`Unity/Assets/Settings/AssetBundleCollectorSetting.asset`（`DefaultPackage`，全部启用 `AddressByFileName`）已固定预设下列目录，新项目直接落位即可：

| Group | CollectPath | PackRule | FilterRule | 用途 |
| :--- | :--- | :--- | :--- | :--- |
| `Prefab` | `Assets/Res/Prefab` | `PackDirectory` | `CollectPrefab` | `CollectPrefab` 仅把 `.prefab` 暴露为可寻址入口，按子目录分包（如 `Prefab/Unit/`、`Prefab/Effects/`、`Prefab/Spine/`）；**同目录可同时放这些 Prefab 私有依赖的贴图、材质、网格、Spine 数据等资源**，随 Prefab 自动打进包，不需要也不应搬去 `LoadAssets/` |
| `LoadAssets` | `Assets/Res/LoadAssets` | `PackDirectory` | `CollectAll` | 所有按名动态加载的散图（`UI/<分类>/`）、音频（`Audio/`）与其他动态资产 |
| `YIUI` | `Assets/Res/YIUI` | `PackDirectory` | `YIUIFilterRule` | 仅收 `/Prefabs/` 下的正式 UI Prefab；`Source/` 与 `Sprites/` 随 Prefab 依赖自动进包 |
| `Scene` | `Assets/Res/Scenes` | `PackSeparately` | `CollectScene` | 可按名切换的场景文件 |
| `Config` | `Assets/Res/Config` | `PackDirectory` | `CollectAll` | 静态配置表/关卡数据 |
| `I2Localization` | `Assets/Res/I2Localization` | `PackDirectory` | `CollectAll` | 多语言资源 |
| `AotDlls` / `Code` / `RedDot` | `Assets/Res/{AotDlls,Code,RedDot}` | `PackDirectory` | `CollectAll` | 框架内置热更 DLL 与红点配置 |

### 资源落位四条铁律

1. **默认不改收集器**：直接将新资产放到预设目录中，不手改 `AssetBundleCollectorSetting.asset`；确需新增顶层目录须同步更新收集器并通过 EditMode `Asset` 门禁。
2. **动态与静态共图不复制**：同一张图既贴在 Prefab 上又要运行时按名动态加载时，**只放 `Res/LoadAssets/UI/`** 并让 Prefab 直接引用，绝不复制双份。
3. **可寻址文件名全局唯一**：`AddressByFileName` 下全包文件名不得重名（含大小写冲突），统一带业务前缀命名（如 `shop_icon`、`sfx_click`）。
4. **纯依赖资产不进 `LoadAssets/`**：仅被 Prefab 引用的贴图、材质、字体、Spine 骨骼等随 Prefab 依赖自动进包，不要单独放进 `LoadAssets/`。

## 贯穿示例（以「玩家点击领取任务奖励」为例）

1. **UI（`YIUIComponent/`）**：响应按钮点击，把「请求领奖（含目标 ID）」转发给玩法主控或调用 `Module` 公开方法，不做胜负/资格最终裁决，也不直接改 `ModuleData`。
2. **玩法主控（`Gameplay/`）**：若依赖本局状态（如关卡是否通关、当前阶段是否允许领奖），由主控校验并调用 `Module` 自身声明的公开方法（禁止直接写 `ModuleData` 字段/生成属性/集合）。
3. **存档模块（`Module/`）**：所有状态变更收口在 `Module` 方法内——校验是否重复领取、原子发放奖励并标记存档脏，不播音效也不直接操作 UI。
4. **表现回流（`YIUIComponent/` + `Gameplay/`）**：UI 通过数据监听或主控通知刷新余额、播放领奖动画与音效。

## 延伸阅读

- 目录底层契约、ET `Entity`/跨 `await`、存档与资源/音效 API：`.trellis/spec/framework/core-contracts.md`
- 玩法主控装配、单状态机、重开防异步漂移：`.trellis/spec/gameplay/architecture.md`
- YIUI 面板生命周期、随关释放换图、动画一键回收与数据监听：`.trellis/spec/ui/yiui-contracts.md`
