# Project Agent Rules

> AI 执行仓库改动时，必须遵守以下约束并运行对应门禁。`Share.Analyzer.dll`、`Share.SourceGenerator.dll`、`Tests/PlayerDataStore.Tests/` 与 `Unity/Assets/Tests/` 只自动检查各自覆盖的规则；纯规则约束仍须由 AI 在改动时遵守。门禁失败时按输出中的 `Why:` 与 `Fix:` 修复。

## 硬约束（测试无法替代）

- 改 `Share/Analyzer` 或 `Share/Share.SourceGenerator` 后，必须手动执行 `dotnet build Share/Analyzer/Share.Analyzer.csproj -c Release` / `dotnet build Share/Share.SourceGenerator/Share.SourceGenerator.csproj -c Release` 重建 `Unity/Assets/Plugins/Share.*.dll`。
- 禁止手动修改 `Unity/Assets/Scripts/Game/YIUIGen/` 下由 YIUI 自动生成的绑定代码（改 UI 结构通过 Prefab 与 YIUI 重新生成）。
- 多语言只允许修改 `Unity/Assets/Editor/I2Localization/I2Languages.asset`（唯一真源），改后通过 YIUIAutoTool 多语言窗口或 `UII2LocalizationModule.ExportAllCsv(tips: false)` 导出生成 `Unity/Assets/Res/I2Localization/I2_*.csv`；禁止直接手改 `Unity/Assets/Res/I2Localization/I2_*.csv`，禁止手写 C# 翻译字典绕过 I2。
- 新建 `.cs` / `.asmdef` 不手写 `.meta`，交由 Unity Editor 自动生成。
- 新玩法默认直接按 ET/Unity 既有结构开发（`Gameplay`/`Module`/`YIUIComponent`/`Scene`），不强拆 Model/View；仅当纯规则或数值逻辑复杂且自然可脱离 Unity 时，按需抽取纯 C# 逻辑类。
- 行级豁免仅允许附带原因、过期日期与人工审批（过期自动失败）：
  `// correct-allow: <rule> | reason: <why> | expires: YYYY-MM-DD | approved: <human>`
- 不写无用注释与多余 `Log`；默认中文回复。

## 测试触发与执行

- **改 `Share/Analyzer` / `Share/Share.SourceGenerator`**：先 `dotnet build Share/Analyzer/Share.Analyzer.csproj -c Release` / `dotnet build Share/Share.SourceGenerator/Share.SourceGenerator.csproj -c Release`，再跑全量离线测试。
- **改 C# 代码**：`dotnet test Tests/PlayerDataStore.Tests/PlayerDataStore.Tests.csproj --filter "TestCategory=Code"`
- **删/移 Unity 资产或提交前**：`dotnet test Tests/PlayerDataStore.Tests/PlayerDataStore.Tests.csproj`（全量含 `.meta`/GUID；仅复查 `.meta` 加 `--filter "TestCategory=Asset"`）。
- **改 Prefab / Scene / 材质 / YIUI 绑定 / YooAsset 收集器**：跑 Unity EditMode（`Asset`；当前覆盖 Prefab/Scene `Missing Script`、材质/错误 Shader、YIUI 绑定、TMP 静态文本字形与 YooAsset 收集器/可寻址地址唯一性）。
- **改核心玩法 / 组件生命周期 / UI / 场景切换 / 音效 / 资源加载**：跑 Unity PlayMode（`Integration`）。
- **改启动 / 玩法 / UI / 场景 / 存档等玩家链路**：须确认 Unity 零报错编译，并通过 `aibridge` 实跑核验运行日志与画面。
- **Unity 测试执行方式**：
  - Editor 运行中：通过 `Unity/AIBridgeCache/CLI/AIBridgeCLI`（`aibridge` skill，无独立 TestRunner 子命令）执行 `CodeExecuteCommand_Execute --raw --timeout 300000`，以 C# 调用 `TestRunnerApi` 运行目标 `EditMode|PlayMode` 与 `Asset|Integration`。
  - 无运行中 Editor：执行 Unity CLI `-batchmode -projectPath Unity -runTests -testPlatform EditMode|PlayMode -testCategory Asset|Integration`。
  - 两者均不可用时，必须在回复末尾明确标注未执行的 Unity 测试项。

## 规则与门禁对应

| 规则 | 门禁覆盖 | AI 执行要求 |
|---|---|---|
| ET 代码契约（含 `ET0015` 放行深度不可变静态集合、`ET0022` 跨 `await` 裸 `Entity`/`Scene` 局部与参数校验、`ET0034` UI/Gameplay 禁直接写 `ModuleData`、`ET0035` 跨程序集与 `Game/Framework/` 封口、`ET0037` 禁 `Root()` 加载器与 UI 直调 `LoadAsset<Sprite/Texture>`）、存档生成与 `PlayerSaveComponent.TryFlushNow()` 关键刷盘契约、业务层 API 边界、`*ForTest`/`Simulated*`/`Forced*` 正式包隔离、`Game/` 与 `Res/` 顶层目录白名单、`Game/Module/` 禁 `*Rules`/`*Catalog` 文件、程序集与 HybridCLR 配置 | `Share.Analyzer.dll`（Unity 编译全量检查）、`Share.SourceGenerator.dll`、`Tests/PlayerDataStore.Tests/`（离线 `ETAnalyzerEnforcementTests` 仅对 `PlayerDataStore.Tests.csproj` 链接子集运行 Roslyn 分析器；`async void`、业务层边界、测试入口隔离、关键刷盘、目录白名单与 `Game/Module/` 命名扫描覆盖全量脚本/目录） | 按改动范围运行对应 Code 测试；修改分析器或生成器时先构建并同步 Unity 插件 DLL，未链接到离线项目的脚本须在 Unity 编译确认分析器零报错。 |
| Unity `.meta` 孤立文件与重复 GUID | `Tests/PlayerDataStore.Tests/` 的 Asset 测试 | 删除或移动资产时同步处理 `.meta`，完成后运行全量离线测试。 |
| Prefab/Scene `Missing Script`、材质/错误 Shader、YIUI 绑定与 YooAsset 收集器/地址完整性 | `Unity/Assets/Tests/` 的 EditMode Asset 测试 | 修改相关资产或收集器后运行 EditMode Asset 测试（配置表内容等当前未覆盖）。 |
| 玩法组件、UI、场景、音效与资源加载运行行为 | `Unity/Assets/Tests/` 的 PlayMode Integration 测试（经 `GameRuntimeTestHost` 从 `Init.unity` 走到 `GameReady` 的真启动，提供 `FindOpenPanel<T>` / `WaitPanelClosedAsync<T>` / `ClickButton<T>` / `ColdRestartPreservingSaveAsync` 公共辅助与 teardown 自动断言，覆盖真实 YIUI/YooAsset 面板开关、`SceneReadyComponent`、`PrefabPool`、`NumericComponent`、`TriggerComponent` 与 `SoundComponent` 基础生命周期） | 修改相关运行逻辑后运行 PlayMode Integration 测试；涉及新玩法/UI/资源/存档链路时基于 `GameRuntimeTestHost` 复用公共辅助补齐 PlayMode 测试。 |
| 禁止手改 `YIUIGen/`、新建 `.cs` / `.asmdef` 不手写 `.meta`、多语言只改 `I2Languages.asset` 并导出 `I2_*.csv`（禁手改 CSV 与手写 C# 翻译字典） | 当前无对应自动门禁 | AI 必须直接遵守约束；不要把其他资产完整性测试视为这些规则已被自动检查。 |

## 新增测试约定

- **离线测试 vs PlayMode 集成二分法**：
  - **纯 C# 规则 / 数值 / 存档编解码 / Roslyn 与全仓静态扫描**放到 `Tests/PlayerDataStore.Tests/`（代码检查标 `[Category("Code")]`，资产文件扫描标 `[Category("Asset")]`）。若新玩法抽取了无引擎依赖的纯 C# 规则类，可按需为其建立 `noEngineReferences: true` 的 `.asmdef` 供离线测试直接引用；仍禁止往离线 `.csproj` 手动 link 源码或新增 Stub。
  - **运行态 / 资产测试**放到 `Unity/Assets/Tests/EditMode/`（标 `[Category("Asset")]`）或 `Unity/Assets/Tests/PlayMode/`（标 `[Category("Integration")]`，异步帧步进用 `[UnityTest]`，`[TearDown]` / `[UnityTearDown]` 恢复全局状态并销毁临时对象）。PlayMode `Integration` 必须经 `GameRuntimeTestHost` 走完整启动链抵达 `GameReady` 测试真实 UI、YooAsset 资源、场景切换与存档链路，禁止把纯规则单测塞进 PlayMode 冒充集成，也禁止为迁就测试改软 `Entity.cs`。
- 所有门禁/契约测试的失败信息必须包含「位置 + `Why:` + `Fix:`」。

## 核心开发契约（索引见 `.trellis/spec/index.md`）

- `.trellis/spec/gameplay/casual-game-layout.md`：休闲游戏「什么东西放哪」总览图与四句归属口诀（新建功能或模块前先看）。
- `.trellis/spec/framework/core-contracts.md`：`Game/` 目录职责速查、ET `Entity`/`EntityRef<T>`、存档与监听回收、资源/对象池/音效/相机核心契约。
- `.trellis/spec/gameplay/architecture.md`：`Gameplay/` 与 `Scene/` 的主控装配、单状态机跃迁、重开/切场景异步防漂移契约。
- `.trellis/spec/ui/yiui-contracts.md`：`YIUIComponent/` 与 `YIUIGen/` 的生成边界、面板打开/关闭/清理、动态换图/动画回收/数据监听标准用法及事件契约。

<!-- TRELLIS:START -->
# mini-trellis

Use relevant project knowledge before proposing a design, changing behavior or explaining how the project works. When the current context leaves a gap, open the relevant entry in `.trellis/index.md` or use `mini-trellis-session-insight` for project documents and earlier decisions. Check the source's conditions against the current task. Handle ordinary requests directly.

When the user confirms or corrects a project rule, save it once in the document that owns it unless asked not to save. Use `mini-trellis-remember` (`/mini-trellis:remember` in Claude Code and OpenCode) for ordinary knowledge and project descriptions. Use `mini-trellis-update-spec` for durable contracts and their indexes. Keep conditions, source and implementation status together. Update affected descriptions when behavior changes. Keep task-only decisions and progress in the original plan. A journal entry is optional even with an older guide. Record one on request or for a milestone or handoff worth finding by date. Work with no new knowledge needs no research or journal entry.

Use `mini-trellis-plan` to create a mini task (使用 mini 创建任务) or design a plan. Revise an existing plan at its original path. Use `mini-trellis-task` to find a plan, check its status, or carry out authorized work. A request to find or check a task is read-only.

When the user confirms a choice or changes a plan's scope, update the original plan with the decision and its authorization limits. Verify that each affected request can be followed by name or ID to its work, status and acceptance check. If implementation is also requested, save the decision before or with the first implementation edit and continue within the agreed scope.

Managed by mini-trellis. Edits outside this block are preserved.
<!-- TRELLIS:END -->
