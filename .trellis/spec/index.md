# UnityTemplate 规范索引（`.trellis/spec/`）

> 本目录存放 `UnityTemplate`（ET + YooAsset + YIUI + `PlayerDataStore`）的开发契约；自动化门禁与测试触发命令统一见根目录 `AGENTS.md`。

## 规范文档清单

| 文档 | 适用范围 | 核心内容 |
| :--- | :--- | :--- |
| [casual-game-layout.md](gameplay/casual-game-layout.md) | 全部新功能 / 新游戏开发 | 休闲游戏「什么东西放哪」总览图、四句归属口诀与常见放错坑 |
| [core-contracts.md](framework/core-contracts.md) | `Game/{Bootstrap,Framework,Persistence,Module,Gameplay,Scene}/` | `Game/` 目录速查、ET `Entity`/`EntityRef<T>`、存档与监听回收、资源/对象池/音效/相机契约 |
| [architecture.md](gameplay/architecture.md) | `Game/{Gameplay,Scene}/` | 玩法主控装配、`SceneReady`/`GameReady`、单状态机跃迁、重开/切场景异步防漂移 |
| [yiui-contracts.md](ui/yiui-contracts.md) | `Game/{YIUIComponent,YIUIGen}/` 与 UI Prefab | 生成边界、面板开关清理、`SetSpriteAsync` 随关释放、`TrackBy` 一键停动画与数据监听 |

## 推荐阅读顺序

1. **开工前定落点**：先看 [casual-game-layout.md](gameplay/casual-game-layout.md) 确定文件、资产与测试归属。
2. **编码前按需查契约**：
   - 通用组件、存档、资源、音效、相机 → [core-contracts.md](framework/core-contracts.md)
   - 玩法主控、场景切换、状态机、局内异步 → [architecture.md](gameplay/architecture.md)
   - 面板、弹窗、动态换图、动画与数据监听 → [yiui-contracts.md](ui/yiui-contracts.md)
3. **改完后跑门禁**：按根目录 `AGENTS.md`「测试触发与执行」执行对应测试。
