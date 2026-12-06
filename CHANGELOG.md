# Changelog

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
