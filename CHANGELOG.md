# Changelog

## [2.2.1] - 2026-12-16

### Changed

- 示例 `AudioTestNode` / `TestNode` / `ObjectPoolTestNode`、README 和 Skill（`framework-api.md`「启动与补丁」、`examples.md` 启动器）改用 `await GameEntry.Patch.StartPatchAsync(ct)`，需要 `com.dories.yooassetsystem` 2.1.0+

## [2.2.0] - 2026-12-16

### Added

- 「初始化工程」把包里的 dories-gameframework Skill 复制到工程根目录的 `.claude/skills/` 和 `.agents/skills/`，每次覆盖为包里的版本；目标是软链接时跳过

## [2.1.1] - 2026-12-16

### Fixed

- 工程里没有 `Assembly-CSharp`（脚本全在 asmdef 里，例如执行「初始化工程」之后）时，选中 GameEntry 反复报 `FileNotFoundException`：类型扫描改为只查已加载的程序集，配置里不存在的程序集直接跳过

## [2.1.0] - 2026-12-16

### Added

- 菜单 **Dories → 初始化工程**：按 Skill 的目录约定生成 `Assets/_Project` 目录、各 asmdef、Launch 场景（GameEntry + Launcher）和 Launcher / GameMain 模板，设置 Force Text 与可见 meta；已存在的文件跳过

## [2.0.0] - 2026-12-16

- 发布到 OpenUPM，README 安装方式改为 scoped registry（Git URL 安装无法解析 `com.dories.logging` 依赖）

### Fixed

- 界面资源加载失败时卡在"加载中"：之前 `Instantiate(null)` 抛出后界面永远是加载中，回调和 `await` 不返回，之后再打开都被忽略，弹窗队列停住。现在打 Error 日志、回调 null、撤掉加载记录，弹窗队列接着弹下一个
- 预加载失败时回调完成并撤掉预加载记录，不再对失败的加载调用 `UnloadAsset`
- `DoriesResourceProvider` 改为持有 `AssetRef` 句柄，关闭界面不再强制卸载别人也在用的资源

### Added

- EditMode 测试 `Tests/Runtime`：界面加载失败的行为
- GameEntry Inspector 对已安装但还没有节点的可选系统（ObjectPool、Audio、Storage）显示「添加」按钮，一键生成子节点

### Changed

- `GameEntry.prefab` 只保留 UI 节点，去掉 `ObjectPool`、`Audio`、`Storage` 节点：没装这些包时不再出现 Missing Script。需要的项目在 Inspector 里点「添加」；示例场景 `ObjectPoolTest`、`AudioTest` 已自带对应节点。已有项目里引用的 GameEntry 预制体实例会失去这三个节点，升级后需在 Inspector 里重新添加
- AI Skill `dories-gameframework` 重写：在框架用法之外加入团队开发方法论（基于《游戏编程模式》，结合 HybridCLR 与 Luban）——核心规则放在 `SKILL.md`，细节拆到 `references/`（框架 API、架构与启动链路、代码规范、模式速查、HybridCLR 与 Luban、老项目改造、新项目清单、示例片段）
- Skill 的事件部分改为 `com.dories.event` 2.0 的写法（`GameEvent`、`Subscribe` + `DisposeOnDestroy`、`Enqueue`、可选的 `Acquire` 池），不再依赖 R3

## [1.2.1] - 2026-12-07

### Added

- AI agent Skill `dories-gameframework`（`.agents/skills/dories-gameframework/SKILL.md`）：GameEntry 各系统用法、启动与补丁写法、UI 接口与会抛异常的情况、工程配置与修改框架时的约定；用 `npx skills add 13516093038/dories-framework` 安装。点开头的目录 Unity 不导入

## [1.2.0] - 2026-12-07

### Removed

- 框架内置流程（`GameFramework.Runtime.Procedure`、`GameEntry.Procedure`、GameEntry Inspector 的流程勾选与入口流程）及其测试；游戏流程交由项目自己管理：在场景里挂自己的脚本，`Start` 时各系统已就绪，可直接使用 `GameEntry.UI / Patch / Asset` 等
- 对 `com.inspiaaa.unityhfsm` 的依赖
- 事件系统：`GameEntry.Event`、`DORIES_EVENT_SUPPORT`、对 `com.dories.event` 的引用、`GameEntry` 预制体的 `Event` 节点，以及 `EventTest` 示例；需要事件总线的项目直接使用 `com.dories.event` 或其它方案

### Changed

- 示例改为由场景里各自的 `XxxTestNode` 在 `Start` 中跑补丁并开始，不再需要配置流程；`ProcedureTest` 示例改为用 UnityHFSM 自己管理流程的参考写法（`GameFlowSample`），需要工程自行安装 UnityHFSM

## [1.1.0] - 2026-12-06

### Changed

- 流程改为框架内置并基于 UnityHFSM：`GameFramework.Runtime.Procedure` 下的 `ProcedureSystem`（继承 UnityHFSM `StateMachine<Type, Type, string>`）与 `ProcedureBase`（继承 `ActionState`），不再依赖 `com.dories.fsm`
- 流程回调改为 `public override void OnEnter()` 等无参写法，`ChangeState<T>(fsm)` 改为 `ChangeProcedure<T>()`
- `GameEntry` 每帧驱动流程状态机（`Update` 中 `OnLogic`），流程可使用 UnityHFSM 的条件转换、触发器、ExitTime
- 依赖从 `com.dories.fsm` 改为 OpenUPM 上的 `com.inspiaaa.unityhfsm`，使用方工程需在 OpenUPM scopedRegistry 中加入 `com.inspiaaa`

### Added

- 流程 EditMode 单元测试（`Tests/Runtime`）与流程示例（`Sample~/ProcedureTest`）

## [1.0.6] - 2026-11-30

### Added

- `UISystem.ReleaseAllPanels(params Type[] excludedPanelTypes)`：释放除指定界面外已加载的全部界面（打开的先关闭），加载中的界面不处理；例：换场景时只保留加载幕布

## [1.0.5] - 2026-11-30

### Added

- `UISystem.ReleasePanels(UIGroup)`：释放某个界面组里已加载的全部界面（打开的先关闭），加载中的界面不处理；用于换场景前批量释放，不必遍历 UISystem 下的物体

## [1.0.4] - 2026-11-30

### Added

- `UISystem.IsPanelOpen(Type)` / `IsPanelOpen<T>()`：查询界面是否处于打开状态（加载中、已关闭、未加载返回 false），可在 `ClosePanel` 前判断，避免重复关闭抛异常；UISystem 未初始化时返回 false

## [1.0.3] - 2026-11-27

### Changed

- 重复打开已打开或加载中的界面不再抛异常：打一条警告后忽略，`onComplete` / 返回的任务拿到同一个界面实体（加载中的等加载完成再回调）；弹窗队列（`StartPopupPanel`）遇到这种情况仍抛异常

## [1.0.2] - 2026-10-27

### Changed

- 示例目录 `Sample` 改回 `Sample~`，与 package.json 的 samples 路径一致，未导入时不参与使用方工程的导入与编译
- 包内不再带 `AssemblyScanConfig` 与 `BundleCollectorSetting` 资产，由使用方工程自己持有；避免与工程自有的 YooAsset 收集器配置冲突（YooAsset 要求全工程唯一）

## [1.0.1] - 2026-10-14

### Fixed

- UniTask 与 YooAssetSystem 改为 Git 依赖，避免 Package Manager 按注册表版本号解析失败

## [1.0.0] - 2026-10-14

### Added

- 补齐 UPM 包描述、许可，以及 Runtime / Editor 程序集定义
