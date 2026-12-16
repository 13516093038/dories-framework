# HybridCLR 与 Luban

## 一、AOT 与热更怎么分

| 放 AOT（打进包体，不能热更） | 放热更（DLL 随资源下载） |
|---|---|
| 启动器 `Game.Launcher` | 配置 `Game.Config`（Luban 生成） |
| Dories 框架（GameFramework、`com.dories.*`） | 玩法 `Game.Gameplay` |
| 第三方：HybridCLR.Runtime、YooAsset、UniTask、UnityHFSM、Luban.Runtime、Newtonsoft.Json（以及项目用到的 R3 等） | 界面 `Game.UI` |
| 项目自己确实稳定的基础设施 `Game.Core`（可选） | 入口与流程 `Game.Bootstrap` |

1. **AOT 不能引用热更**。从 AOT 进入热更只有反射调用热更入口这一条路。
2. **AOT 的代价**：改动只能随整包发布。AOT 里只放与玩法无关、接口稳定的东西，改动必须有 EditMode 测试，交付时写明"需要整包更新"。拿不准就先放热更。
3. HybridCLR 商业版的差分混合执行（DHE）可以让 AOT 里改动的函数走解释执行，兼顾性能与热修；社区版没有。

## 二、热更代码的限制

| 限制 | 后果 | 对策 |
|---|---|---|
| 热更程序集里的 `[RuntimeInitializeOnLoadMethod]` 真机不调用 | 编辑器正常、真机没初始化 | 热更代码禁用，初始化只走热更入口 |
| 打进包体的场景 / `Resources` 里的预制体挂了热更脚本 | 真机 Missing Script | 只放 `Res/` 走 YooAsset，DLL 加载后再加载 |
| 执行顺序特性对热更脚本是否生效依版本而定 | 顺序随机 | 不依赖；需要顺序就由一个驱动者按顺序调用 |
| 热更代码只用到的 AOT 类型被 IL2CPP 裁剪 | 真机找不到类型 / 方法 | `HybridCLR/Generate/All` 生成 link.xml；新增第三方 API 调用后重新生成 |
| 热更代码在解释器里执行 | 比原生慢 | 性能底线更严格；Burst / Jobs 只能在 AOT |
| 编辑器下热更程序集已被 Unity 加载 | 再 `Assembly.Load` 会重复 | 启动器 `#if UNITY_EDITOR` 时直接从 `AppDomain` 找 |

## 三、AOT 泛型：最容易"编辑器正常、真机崩"的地方

IL2CPP 打包时只为 AOT 代码里**实际出现过的**泛型实例生成原生代码。热更代码调用 AOT 泛型时：

| 泛型参数 | 表现 |
|---|---|
| 引用类型（class、接口），且 AOT 里有过任一引用类型的实例化 | 共享那份原生代码，不用处理 |
| 引用类型，但 AOT 里从没实例化过这个泛型 | 没有可共享的代码：在 AOT 里补一个实例化，或加载补充元数据走解释 |
| **热更里定义的 struct / enum** | 打包时这个类型不存在，只能加载补充元数据走解释执行；漏了真机报 `ExecutionEngineException` |

`HybridCLR/Generate/All` 生成的 `AOTGenericReferences.cs` 列出的就是后两种。据此决定在 AOT 里补哪些实例化、把哪些 AOT dll 加进补充元数据列表（启动器里 `RuntimeApi.LoadMetadataForAOTAssembly`）。

在 Dories 栈里会碰到的地方：

- **UniTask（影响最大）**：热更里每个 `async UniTask` 方法会生成一个 struct 状态机，`AsyncUniTaskMethodBuilder.Start<TStateMachine>` 拿它做泛型参数。只要热更代码写了 async，就要为 `UniTask.dll` 和 `mscorlib` 加载补充元数据。
- **`com.dories.event`**：事件必须继承 `GameEvent`（class），包里已在 AOT 预留了 `Subscribe` / `Publish` / `Enqueue` / `Acquire` 的 class 实例，热更事件类型直接共享原生代码，不需要为它加载补充元数据。
- **R3**（项目自己用时）：`Subject<T>` 和订阅链上每个操作符都是泛型，热更 struct 会让整条链走解释执行并依赖 R3 的补充元数据；同样用 class。
- **UnityHFSM**：`StateMachine<TOwnId, TStateId, TEvent>`。**状态 id 用 `string` 或 `Type`**，不用热更里定义的 enum。
- **Storage / Newtonsoft.Json**：反射处理热更类型本身没问题，但反序列化 `List<热更 struct>`、`Dictionary<string, 热更类型>` 时会 `MakeGenericType` 构造 AOT 泛型，同样需要补充元数据；裁剪也可能删掉反射用到的成员，靠 link.xml 保留。
- **MessagePipe、VContainer 等泛型 / DI 库**同理：纯 IL2CPP 下没问题（要显式注册每个消息类型），HybridCLR + 热更 struct 时整套走解释，DI 容器的 `MakeGenericType` 也依赖补充元数据。
- 泛型参数约束为 class 的框架 API（`UISystem` 的 `XxxPanel<T>`、`LoadAssetAsync<T>` / `AssetRef<T>`、`ReferencePool.Acquire<T>`）属于第一种，正常用。

性能上：事件、状态切换这类每帧几次到几十次的调用，解释执行慢一些也感觉不到；高频路径（每颗子弹、每个单位每帧）不要走泛型事件总线，直接调用。新版 HybridCLR 配合 IL2CPP "Faster (smaller) builds" 的完全泛型共享可以省掉大部分补充元数据，以所用版本的官方文档为准。

**流程**：每次改完热更代码、打包前执行 `HybridCLR/Generate/All` → 编译热更 DLL → 把热更 DLL 和补充元数据 DLL 复制为 `Res/HotUpdateDlls/*.dll.bytes`。

## 四、Luban：配置即"类型对象"

| 书中模式 | ScriptableObject 写法（不用） | Luban 写法 |
|---|---|---|
| 类型对象 | 每种敌人一个 `.asset` | `TbEnemy` 的一行，`Cfg.Tables.TbEnemy.Get(id)` |
| 享元 | 所有实例共享一个 SO | 所有实例共享同一个只读 bean |
| 原型 | SO 的 Parent 字段 | 多态 bean；数值差异直接复制行 |
| 字节码 | — | 多态 bean 列表：技能 = 一组 `Effect`，代码只解释执行 |
| 配置不可改 | 靠约定 | 生成字段 `readonly`，编译器保证 |

规则：

1. **唯一入口是静态的 `Cfg.Tables`**（项目 `Config/Extensions/Cfg.cs`，写法见 `examples.md`）。不包成服务、不做 `IConfigService`：Luban 是定死的选型，业务直接用生成类型，多包一层挡不住任何变化。配置只读、全局，不违反"禁止单例"。
2. `Cfg.Initialize` 只在热更入口调用；加载前访问 `Cfg.Tables` 抛明确异常。数据用 `GameEntry.Asset.LoadRawFileBytesAsync` 从 `Res/Config/` 读。
3. 业务代码在 `Awake` 按 id 解析单条配置并缓存，不缓存整张表。运行时重载用 `Cfg.Reload`，需要跟着生效的系统监听 `Cfg.Reloaded`。
4. **配置里只放资源地址**，资源用 `GameEntry.Asset` 加载、`GameEntry.ObjectPool` 按地址分池。地址字段加路径校验器，配错在导表时就报错。
5. 跨表引用用 `ref` 校验器。
6. **配置数据也是热更内容**：改表结构 = 改生成代码 = DLL 和数据必须一起更新，版本匹配。
7. 生成代码不手改，便捷方法写 partial / 扩展方法放 `Config/Extensions/`。
8. 运行时可变状态和配置分离：`_current = config.MaxHp`。
9. 枚举在 Luban 里定义，代码和表共用一份。

Luban 工程目录（与 Assets 同级）：

```
Luban/
├── luban.conf
├── Defines/        # 表结构 xml：enemy.xml、ability.xml……
├── Datas/          # 策划 Excel
└── gen.sh / gen.bat   # 代码 → Assets/_Project/Scripts/Config/Gen/，数据 → Assets/_Project/Res/Config/
```

新增字段 / 表：先改 `Defines/*.xml`，说明策划要在哪个 Excel 加哪些列，再按生成后的类型和命名写代码；不确定时先读生成文件。
