---
name: dories-gameframework
description: >
  How to write Unity game code on the Dories GameFramework (com.dories.gameframework)
  with HybridCLR hot update and Luban config: the framework API (GameEntry.UI /
  Asset / Patch / ObjectPool / Audio / Storage, UIPanelEntity, AssetRef), plus the
  team's architecture and coding rules (assembly layout, AOT vs hot update,
  dependencies and lifecycles, events, state machines with UnityHFSM, object
  pooling, performance floor, old-project refactoring). Use when writing or
  reviewing gameplay/UI/startup code in a project that uses Dories, designing a
  new feature or project, refactoring legacy code (singletons, Find, polling,
  hard-coded config), wiring Luban tables or HybridCLR, or editing GameFramework
  itself. Triggers include GameEntry, UIPanelEntity, OpenPanelAsync, AssetRef,
  打开界面, 弹窗, 启动流程, 补丁, 热更, HybridCLR, Luban, 配置表, 对象池, 音效,
  存档, 事件, 状态机, 单例, 代码规范, 目录结构, 架构, 老项目改造, 重构, 新项目.
---

# Dories GameFramework 与开发方法论

这套规则基于《游戏编程模式》（https://gpp.tkchu.me/），落在 **Dories 框架 + HybridCLR 热更 + Luban 配置** 上。目标：新项目照着搭，老项目照着改，人和 AI 用同一套写法。

本文件是必须遵守的核心规则。需要细节时读 `references/` 下对应文件，**照着里面的写法写，不要另起风格**：

| 需要 | 读 |
|---|---|
| 框架各系统怎么调用、会抛什么、启动与补丁、工程配置 | `references/framework-api.md` |
| 目录、程序集划分、依赖方向、启动链路、流程与作用域 | `references/architecture.md` |
| 命名、注释、MonoBehaviour、事件、序列化、性能、异步、提交前自检 | `references/coding-standards.md` |
| 某个模式（命令、状态、对象池、脏标记……）在本栈里怎么做 | `references/patterns.md` |
| AOT/热更划分、热更限制、AOT 泛型、Luban 规则 | `references/hybridclr-luban.md` |
| 接手老项目、坏味道对照、单例迁移 | `references/refactoring.md` |
| 开新项目第一周做什么 | `references/new-project.md` |
| 可以仿写的代码片段 | `references/examples.md` |

细节以框架源码和各包 `README.md` 为准。框架包在 `Assets/GameFramework`（Dories 工程内是子模块）或 `Library/PackageCache/com.dories.*@*`。

## 一、框架提供什么、不提供什么

框架只提供**机制**，不提供业务，也不替项目做架构选择。

| 需要 | 用什么 |
|---|---|
| 界面 | `GameEntry.UI`（`UISystem` + `UIPanelEntity` 子类） |
| 资源 | `GameEntry.Asset`（`AssetLoaderEntity`，返回 `AssetRef<T>` 句柄） |
| 热更新下载 | `GameEntry.Patch`（`PatchEntity`） |
| 频繁生成的物体 | `GameEntry.ObjectPool`（`GameObjectPoolEntity`，按资源地址分池） |
| 音乐、音效 | `GameEntry.Audio`（`AudioEntity`） |
| 存档 | `GameEntry.Storage`（`StorageEntity`） |
| 跨系统事件 | `com.dories.event` 的 `EventEntity`（事件继承 `GameEvent`，不依赖 R3），独立包，不在 GameEntry 上 |
| 游戏流程、玩法状态机 | UnityHFSM（OpenUPM `com.inspiaaa.unityhfsm`），参考 `Sample~/ProcedureTest/Scripts/GameFlowSample.cs` |
| 配置 | Luban 生成代码 + 项目自己的静态入口 `Cfg.Tables` |

**框架没有、不要编造的东西**：`ProcedureBase` / `GameEntry.Procedure` / `ChangeState`；`GameEntry.Event`；服务注册表、作用域、DI 容器（项目自己决定：VContainer 或自写，见 `architecture.md`）；`UnloadAsset(地址)`（已改为句柄）；定时器模块（用 UniTask `Delay` 或 R3 `Observable.Timer`）。

**框架里不放业务**：补丁界面、登录、下载确认、失败重试、具体流程都写在项目里。

## 二、核心原则

1. **只在常变的地方解耦。** 写接口前问"现在或下个月有第二个实现吗？"两个都否就不抽象。玩法、数值、技能、UI 流程常变，值得数据化；存档格式、底层工具少变，直接写。
2. **数据和逻辑分离。** "种类"是 Luban 表里的一行，不是一个类。配置只读，运行时可变的值复制到实例字段。配置里只放资源地址，资源用 `GameEntry.Asset` 加载。
3. **依赖可见，生命周期明确。** 不新增 `static Instance` 单例。框架系统是应用级的，用 `GameEntry.Xxx` 静态访问；游戏自己的服务属于哪一段（应用 / 登录会话 / 某个流程）就在那一段开始时创建、结束时释放，具体用什么容器由项目定。寿命长的对象（池化物体）不能缓存寿命短的服务。
4. **通信分层，近处直连，远处发事件。** 同对象直接引用；父子 / 所属关系用 C# `event`；跨系统、互不认识才用事件总线。理解一段逻辑需要同时看两端时，不要用事件。
5. **生命周期有纪律。** 每个 `+=` / `Subscribe` / `AddListener` 都有对应的退订；每个 `AssetRef` 都有所有者负责 `Dispose`；异步可取消。
6. **先正确，再测量，最后优化。** 开发期守住性能底线；优化要有真机 Profiler 数据。热更代码在解释器里跑，底线更要守。

## 三、必须遵守的规则

### HybridCLR

- **框架包和稳定的基础设施在 AOT，业务全部热更。** AOT 不能引用热更；从 AOT 进入热更只有一条路：启动器反射调用热更入口。不确定放哪就放热更。
- 热更代码**禁止** `[RuntimeInitializeOnLoadMethod]`（真机不调用）；**不依赖** `[DefaultExecutionOrder]` / Script Execution Order。初始化只走热更入口。
- 挂热更脚本的预制体、场景只能放资源系统里（`GameEntry.Asset` 加载），不能放 `Resources/` 或 Build Settings 里的场景。Build Settings 只放启动场景。
- 热更代码调用 AOT 泛型（UniTask、UnityHFSM、R3、框架的泛型 API）时注意泛型参数：热更里定义的 struct/enum 只能走解释执行且需要补充元数据。事件继承 `GameEvent`（class），状态机 id 用 `string` / `Type`。新用到 AOT 泛型或第三方 API 后提醒执行 `HybridCLR/Generate/All`。详见 `hybridclr-luban.md`。

### Luban

- 配置唯一入口是项目的静态 `Cfg.Tables`，不包成服务或 `IConfigService`。`Cfg.Initialize` 只在热更入口调用。
- MonoBehaviour 只序列化**配置 id**（`[SerializeField] private int _enemyId;`，Tooltip 写表名），`Awake` 里解析成单条配置并缓存，配错立刻报错；不缓存整张表。
- 不手改生成代码；便捷方法写 partial / 扩展方法。改表结构先改 xml 定义，说明 Excel 要加哪些列，再按生成后的类型写代码（不确定先读生成文件）。
- 同类行为差异（技能、Buff）用多态 bean 效果列表 + 执行器表达，不要一个行为一个类。

### 资源与对象池

- `LoadAssetAsync<T>` / `LoadAssetSync<T>` 返回 `AssetRef<T>`：资源在 `.Asset`，用完 `Dispose()`。**每个 AssetRef 必须有所有者**：存成字段，在 `OnDestroy` / 流程退出 / 持有它的类的 `Dispose` 里释放。不要只取 `.Asset` 就把句柄丢掉。加载失败返回 null，不用释放。
- 同一地址只能按一种类型加载（类型不匹配返回 null 并报错）。
- 频繁生成 / 销毁的物体用 `GameEntry.ObjectPool.SpawnAsync(地址)` / `Despawn(go)`，不要 `Instantiate` / `Destroy`。池化物体借出 / 回收会触发 `OnEnable` / `OnDisable`，在里面**重置全部运行时状态、清空引用**；池化物体不会销毁，挂在它身上的 AssetRef 不能等 `OnDestroy` 释放。

### MonoBehaviour

- `Awake` 取自身组件、解析配置 id；`OnEnable` / `OnDisable` 成对订阅 / 退订；`Start` 访问其他对象（此时 `GameEntry.*` 已就绪）。
- 字段用 `[SerializeField] private` + `_camelCase`；改序列化字段名加 `[FormerlySerializedAs]`。
- 运行时代码禁止 `GameObject.Find*`、`FindObjectOfType` / `FindObjectsByType`、`SendMessage`、字符串 `Invoke`、`Resources.Load`。
- 逻辑放纯 C# 类（状态机、属性计算、规则），MonoBehaviour 只做桥接；玩法状态用代码状态机，Animator 只管表现。空 `Update` 删掉。

### 性能底线（热路径：Update、Tick、事件回调）

不得：未缓存的 `GetComponent` / `Camera.main`、`new` 集合、LINQ、字符串拼接、捕获变量的闭包、`tag ==`（用 `CompareTag`）、分配数组的物理查询（用 `NonAlloc`）、每次查表。UI 文本、血条在事件回调里直接刷新（TMP 用 `SetText("{0}", value)`）；只有刷新很贵（重建列表）时才用脏标记，且不要每个组件各写 `LateUpdate` 检查 `_isDirty`。

### 代码风格

- 类型 / 方法 / 属性 / 事件 PascalCase；私有字段 `_camelCase`；接口 `I` 前缀；事件用过去式（`Died`、`HealthChanged`）；布尔 `is/has/can` 开头。
- **XML 文档注释用多行式**：`/// <summary>` 独占一行，说明文字另起一行，`/// </summary>` 独占一行；不写单行式。公共 API 必须有注释。注释写"为什么"。
- 业务方法和私有辅助方法默认写成实例方法，只有确实需要静态语义才用 `static`。
- 异步用 UniTask，接受 `CancellationToken`（MonoBehaviour 里传 `destroyCancellationToken`）。生命周期入口要等待时保留同步的 `void Start()`，在里面调用 `XxxAsync().Forget()`（`private async UniTaskVoid`），不写 `IEnumerator Start()`。不写 `async void`。

## 四、做事的顺序

**写新功能**：
1. 先定它在哪个程序集（AOT / 热更、哪一层）和哪个功能目录，它的状态属于哪个阶段（应用 / 会话 / 流程）。
2. 先定数据（Luban 表），再定事件，最后写行为。
3. 纯逻辑在 EditMode 测试里覆盖。
4. 交付时说明：Luban 要新增或修改的表和列、预制体要挂的组件和要填的配置 id、资源放哪个收集目录、是否需要 `HybridCLR/Generate/All`、改了 AOT 代码时写明"需要整包更新"。

**改老代码**：一次只做 `refactoring.md` 坏味道表里的一行；保持可编译、行为不变；删旧 API 前先标 `[Obsolete("改用 ...")]`；完成后列出改了哪些文件、调用点变化、需要人工检查的地方（Inspector 引用、重新导表、重新生成 HybridCLR）。

## 五、修改 GameFramework 本身时

- 改 `.prefab` / `.unity` 走 Editor（`unity command`），不要手改 YAML。
- 示例在 `Sample~`，Unity 不导入。要在 Editor 里跑就临时拷进 `Assets`，提交前删掉拷贝；不要把 `Sample~` 改名后提交。
- 新系统做成独立的 `com.dories.*` 包：`IXxxProvider` + YooAsset 实现（Inspector 用 `[SerializeReference]` 选择）、可选 `packageName`、Play Mode 监视 Inspector、EditMode 测试、GameEntry 子节点、`Sample/` 场景。GameFramework 的 Runtime 和 Editor asmdef 都用 versionDefines 定义 `DORIES_XXX_SUPPORT`，`GameEntry` 里用 `#if` 加静态属性，`GameEntryInspector.DrawOptionalSystems` 里加「添加」按钮；节点不放进 `GameEntry.prefab`。
- 框架里不放业务；不要为某一个功能的需要往 GameEntry 上加字段。
- 改了公开 API：同步改本 skill（`SKILL.md` 和 `references/framework-api.md`）、`README.md`、`CHANGELOG.md`，并升 `package.json` 版本。
