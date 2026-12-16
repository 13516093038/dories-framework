# 架构：目录、程序集、启动、流程

## 一、目录结构

```
<工程根>/
├── Assets/
│   ├── _Project/                    # 本项目所有自有内容（下划线排在最前）
│   │   ├── Scripts/
│   │   │   ├── Launcher/            # 【AOT】启动场景脚本：补丁、补充元数据、加载热更 DLL、反射调用热更入口
│   │   │   ├── Core/                # 【AOT，可选】项目自己的稳定基础设施；Dories 已提供的不要重复写
│   │   │   ├── Config/              # 【热更】Luban 生成代码
│   │   │   │   ├── Gen/             #   导表覆盖，禁止手改
│   │   │   │   └── Extensions/      #   Cfg 静态入口、partial / 扩展方法
│   │   │   ├── Gameplay/            # 【热更】按"功能"分目录：Player/ Enemies/ Abilities/ Combat/ Session/
│   │   │   ├── UI/                  # 【热更】UIPanelEntity 子类、界面逻辑
│   │   │   ├── Bootstrap/           # 【热更】热更入口、流程状态机（UnityHFSM）
│   │   │   └── Editor/              # 编辑器扩展（导表、打包：生成 DLL → 复制为 .bytes）
│   │   ├── Res/                     # 全部走 YooAsset 收集的资源
│   │   │   ├── Config/              #   Luban 导出数据 *.bytes
│   │   │   ├── HotUpdateDlls/       #   热更 DLL 与补充元数据 DLL（*.dll.bytes）
│   │   │   ├── Prefabs/             #   挂热更脚本的预制体只能放这里
│   │   │   ├── UI/  Audio/  Scenes/
│   │   ├── Art/                     # 美术源资源
│   │   ├── Scenes/Launch.unity      # Build Settings 唯一场景：GameEntry 预制体 + Launcher
│   │   └── Settings/
│   ├── GameFramework/ 或 Packages/  # Dories 框架（AOT）
│   ├── HybridCLRGenerate/           # AOTGenericReferences.cs、link.xml，生成的，不手改
│   └── Tests/EditMode/
├── Luban/                           # Luban 工程（与 Assets 同级）：luban.conf、Defines/*.xml、Datas/*.xlsx、gen 脚本
└── CLAUDE.md / AGENTS.md
```

规则：
1. **按功能分，不按类型分。** `Gameplay/Enemies/` 里放 `Enemy.cs`、`EnemySpawner.cs`、`EnemyEvents.cs`；不要建 `Controllers/`、`Managers/`。
2. 自有内容全部在 `_Project/` 下，第三方永远在外面。
3. 不用 `Resources/`；挂热更脚本的预制体、场景只放 `Res/`。
4. Build Settings 只放 `Launch.unity`。
5. 配置不在 Assets 里手改：策划改 `Luban/Datas/*.xlsx`，导表产出 `Res/Config/*.bytes`。

命名：脚本 PascalCase、文件名 = 类名；Luban 表 `Tb` + PascalCase，xml 字段 snake_case；预制体变体加后缀（`Goblin_Elite`）；材质 / 贴图 `M_` / `T_` 前缀；文件夹 PascalCase 复数。命名空间与目录对应（`Game.Gameplay.Enemies`），Luban 生成代码保持 Luban 的命名空间（`cfg.enemy`）。

## 二、程序集与依赖方向

```
                        （只能反射调用）
Game.Launcher [AOT] ─ ─ ─ ─ ─ ─ ─ ─ ─ ─►  Game.Bootstrap.GameMain.Start

[热更] Game.Bootstrap ──► Game.UI ──► Game.Gameplay ──► Game.Core [AOT，可选]
             │              │              │
             └──────────────┴──────────────┴──► Game.Config ──► Luban.Runtime [AOT]
             └──────────────┴──────────────┴──► GameFramework / com.dories.* / UniTask / R3 / UnityHFSM [AOT]
```

- **箭头只能往右**，由 asmdef 强制。`Gameplay` 不认识 `UI`；`Gameplay` 想通知 `UI` 就暴露事件或发事件。
- **热更可以引用 AOT，AOT 不能引用热更。** Dories 框架、GameEntry 都在 AOT，它们永远不认识游戏代码；游戏代码通过 `GameEntry.*` 使用框架。
- 热更程序集在 `HybridCLR Settings → Hot Update Assembly Definitions` 登记，Launcher **按依赖顺序**加载：Config → Gameplay → UI → Bootstrap。
- 框架里按类型名创建的实现（UISystem 的资源提供者 / 地址解析器、GameEntry 的 Profile / LogSink）如果写在热更程序集里，只有 DLL 加载之后才找得到；这类实现放在 AOT 程序集更稳。

| 程序集 | AOT / 热更 | References |
|---|---|---|
| Game.Launcher | AOT | HybridCLR.Runtime、GameFramework.Runtime、Dories.YooAssetSystem.Runtime |
| Game.Core（可选） | AOT | 不得引用任何热更程序集 |
| Game.Config | 热更 | Luban.Runtime |
| Game.Gameplay | 热更 | Game.Config、框架和第三方按需 |
| Game.UI | 热更 | Game.Gameplay、Game.Config、GameFramework.Runtime、TMP |
| Game.Bootstrap | 热更 | 以上全部 + UnityHFSM |
| Game.Tests.EditMode | 仅编辑器 | 被测程序集 + TestRunner |

## 三、启动链路

```
═══ AOT（打进包体）═══
Launch.unity：GameEntry 预制体（各系统 Awake 就绪）+ Launcher
Launcher.Start
  ├─ GameEntry.Patch：初始化资源包、检查版本、下载更新（确认界面、重试属于项目）
  ├─ GameEntry.Asset.SetDefaultPackage(...)
  ├─ 补充元数据：LoadRawFileBytesAsync(AOT dll) → RuntimeApi.LoadMetadataForAOTAssembly
  ├─ 按依赖顺序加载热更 DLL（编辑器下跳过，直接从 AppDomain 找，避免重复加载）
  └─ 反射调用 Game.Bootstrap.GameMain.Start()                ← AOT 段结束
═══ 热更 ═══
GameMain.Start
  ├─ Cfg.Initialize（数据用 GameEntry.Asset 读 Res/Config/*.bytes）
  ├─ 创建应用级的游戏服务（项目自己的，框架系统已在 GameEntry 上）
  └─ 建流程状态机（UnityHFSM），挂到一个常驻 MonoBehaviour 上每帧 OnLogic
       Login → Lobby → Battle ……
```

- Launcher 改了只能重新出包，保持最小。
- 编辑器里想从任意场景直接 Play：Launcher 里放一个仅编辑器生效的快速启动（`#if UNITY_EDITOR`，AOT 里可以用 `RuntimeInitializeOnLoadMethod`），跳过补丁直接调用热更入口。

## 四、流程与生命周期

游戏的生命周期就是一个状态机：补丁 → 登录 → 大厅 → 对战。框架不内置流程系统，项目用 UnityHFSM 自己建（参考 `Sample~/ProcedureTest/Scripts/GameFlowSample.cs`，嵌套状态机见示例里的 `Game` 子状态机）。

每个流程状态就是一个生命周期范围：

1. **进入时只做编排**：创建本流程的服务和数据、发起加载、打开界面；玩法规则写在服务和系统里。
2. **本流程拿到的东西都登记到一个可释放集合**（`AssetRef`、事件订阅、本流程创建的服务），退出时统一逆序释放。R3 的 `CompositeDisposable` 或一个 `List<IDisposable>` 都行。
3. **服务先于场景**：场景物体会在 `Awake` / `OnEnable` 里取本流程的东西，所以先创建、再加载场景。
4. **加载是异步的**，加载中可能被切走：用 `CancellationToken` 或在回调里检查状态还是不是当前流程。
5. **流程间传数据用强类型**（目标流程的方法参数、会话对象），不用字符串黑板。
6. 横跨多个流程的生命周期（登录会话：登录成功到回到登录）不挂在单个流程上，由流程状态机的持有者管理。
7. 状态 id 用 `string` 或 `Type`，不要用热更里定义的 enum（HybridCLR 原因见 `hybridclr-luban.md`）。

### 游戏自己的服务放哪

框架系统用 `GameEntry.Xxx`。游戏自己的服务（钱包、背包、战斗规则）：

- **按阶段划分归属**：应用级（进程内一直在）、会话级（登录到登出）、流程级（进入到离开某流程）。新服务先问"它属于哪个阶段"，不要默认做成全局的。
- **怎么让使用方拿到**由项目决定：直接传参 / 构造注入（首选，依赖最清楚）、项目自己的注册表、或 VContainer。框架不提供，也不强制。
- 无论用哪种，都遵守：使用方只缓存**寿命不短于自己**的服务；池化物体这种跨流程复用的对象，要在 `OnEnable` 重新取流程级服务、`OnDisable` 置空。
- 例外：已定死、只读的基础设施可以静态访问，例如 Luban 的 `Cfg.Tables`。

## 五、通信分层

| 距离 | 方式 | 例子 |
|---|---|---|
| 同一对象内 | 直接持有组件引用 | `Health` 调 `Animator` |
| 父子 / 所属关系 | C# `event Action<T>`，或 R3 `ReactiveProperty<T>` | `Health.Changed` → `HealthBarView` |
| 跨系统、互不认识 | `com.dories.event` 的 `EventEntity` | 敌人死亡 → 成就、任务、音效 |

发送方和接收方在同一个功能模块里，就别用全局总线。事件里只放 id 和值，不放可能被销毁的对象引用。
