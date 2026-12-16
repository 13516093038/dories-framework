# 模式速查（《游戏编程模式》20 个模式 → Dories + HybridCLR + Luban）

每个模式：Unity / Dories 里已有什么、要补什么、何时用、坑。

## 重访设计模式

### 命令 Command
- **已有**：Input System 的 Action 只是"输入 → 名字"。
- **要补**：玩法动作封装成 `ICommand`，输入层、AI、回放都产出命令，角色只执行命令。
- **何时用**：改键、AI 与玩家共用控制、撤销 / 重做、回放、网络同步输入。
- **坑**：撤销要保存执行前状态；无状态命令可复用，不要每帧 new。

### 享元 Flyweight
- **已有**：`sharedMaterial`、GPU Instancing、SRP Batcher。
- **要补**：同类对象的不变数据放 Luban 表，实例只持有配置对象或 id。
- **坑**：访问 `renderer.material` 会复制材质；只读用 `sharedMaterial`，改单个对象用 `MaterialPropertyBlock`。

### 观察者 Observer
- **已有**：C# `event`、R3、`com.dories.event`。
- **要补**：订阅 / 退订纪律；跨系统才用 `EventEntity`。
- **何时用**：成就、任务、音效、UI 响应这类"知道就行、不影响主流程"的通知。
- **坑**：同步派发，慢监听者拖慢发送者；对象销毁未退订；理解逻辑要同时看两端时别用。

### 原型 Prototype
- **已有**：预制体、Prefab Variant、`Instantiate`。
- **数据层面**：Luban 多态 bean 表达同类变种；纯数值差异直接在表里复制行。
- **坑**：Prefab Variant 嵌套不超过 2 层。

### 单例 Singleton
- **态度**：几乎不用。它隐藏依赖、初始化顺序不可控、不能替换实现做测试。
- **本栈**：框架系统走 `GameEntry.*`（应用级，静态访问可以接受）；游戏自己的服务按阶段创建，传参或由项目的容器提供（见 `architecture.md`）；只读配置走 `Cfg.Tables`。
- **唯一可接受**：无状态的工具，用 `static class`。

### 状态 State
- **已有**：Animator 状态机、UnityHFSM。
- **要补**：玩法逻辑用代码状态机（UnityHFSM 或纯 C#），Animator 只负责表现。分层状态机共享父状态处理通用输入；状态太多就拆成并行状态机（移动 + 装备）。
- **游戏层面**：整个游戏的生命周期也是状态机（补丁 → 登录 → 大厅 → 对战），见 `architecture.md` 第四节。
- **坑**：HybridCLR 下状态 id 用 `string` / `Type`，不用热更 enum。

## 序列模式

### 双缓冲 Double Buffer
- 多个对象"同时"更新并互相读取状态时（元胞自动机、互相影响的 AI 打分），读旧缓冲写新缓冲，帧末交换引用。

### 游戏循环 Game Loop
- **已有**：`Update` / `FixedUpdate` / `LateUpdate`、UniTask 的 `PlayerLoopTiming`。
- **要补**：游戏自己的逻辑时间（暂停、慢动作、局部时间缩放），不要只靠 `Time.timeScale`（也影响 UI 动画；GameEntry 的时间缩放留给测试用）。
- **坑**：低帧率时 `FixedUpdate` 一帧跑多次。

### 更新方法 Update Method
- **已有**：MonoBehaviour 的 `Update`。
- **要补**：上千个同类对象改由一个管理者统一调用 `Tick(dt)`，减少引擎到脚本的调用（热更代码收益更大），也让暂停和顺序可控。框架不提供，需要时项目自己写一个。
- **坑**：迭代中增删对象要延迟处理。

## 行为模式

### 字节码 Bytecode
- **本栈**：Luban 多态 bean 列表 + 执行器。技能 = 一组 `Effect`（伤害、音效、特效、发射投射物……），可嵌套。按类型分派即可，不用做虚拟机。
- **有 HybridCLR 还要吗**：要。改技能仍要程序，数据化后策划改表就能出新技能。
- **坑**：原语要克制，别在表里发明一门编程语言。

### 子类沙箱 Subclass Sandbox
- **本栈**：效果执行器基类 `EffectHandler<TEffect>` 提供 `protected` 工具方法（播音效、按地址生成、范围伤害、执行嵌套效果），每个 Luban 效果类型一个子类。
- **好处**：子类只依赖基类，换音频 / 资源系统只改基类。
- **坑**：基类膨胀成上帝类，把工具方法分组委托给独立对象。

### 类型对象 Type Object
- **本栈**：Luban 表的一行是"种类"，场景里的敌人是"实例"。MonoBehaviour 只序列化 id。
- **坑**：种类间有行为差异时做成可配置的效果列表，不写 `if (id == ...)`；配置里放资源地址并用 Luban 校验器在导表时检查。

## 解耦模式

### 组件 Component
- **已有**：GameObject + Component。
- **要补**：按领域拆（`Health`、`Mover`），不按阶段拆；拆太细会到处 `GetComponent` 和隐式顺序依赖。

### 事件队列 Event Queue
- **本栈**：R3 的 `DelayFrame` / 自己的队列把处理延后；音频请求可合并（同一帧多个相同音效）。
- **何时用**：发送方不关心何时处理；需要合并去重；跨线程回主线程。
- **坑**：处理时数据可能已失效，传 id 和值；处理时再发事件可能形成循环。

### 服务定位器 Service Locator
- **本栈**：框架系统的 `GameEntry.*` 就是一个固定的服务定位器。游戏自己的服务是否用定位器、VContainer 还是传参，由项目决定。
- **书中建议**：可提供空服务（Null Object），未接入时调用方不用判空。
- **坑**：它仍是全局访问点；在初始化时取依赖并缓存，不要散落在各处随取随用。

## 优化模式

### 数据局部性 Data Locality
- **本栈**：Jobs + Burst + `NativeArray<T>`；简单情况用 struct 数组替代 class 列表。
- **HybridCLR**：Burst 代码只能在 AOT 程序集，放进去就不能热修，要记录。只在 Profiler 证明的热点使用。

### 脏标记 Dirty Flag
- **已有**：Transform、Canvas 重建、TMP 网格、`Image.fillAmount` 都自带脏标记，一帧改多次只重建一次。所以文本和血条在事件回调里直接设置，不用自己加脏标记。
- **要补**：读取时才重算的派生数据（带修正的属性）在读时检查脏标记；重建很贵的列表界面（背包、排行榜）变化时只标记，由一个地方在帧末统一刷新一次。
- **坑**：每个修改入口都要设脏，所以修改要收敛到少数方法；不要每个组件各写 `LateUpdate` 检查 `_isDirty`。

### 对象池 Object Pool
- **本栈**：`GameEntry.ObjectPool`，按资源地址分池；纯 C# 对象用 `UnityEngine.Pool.ObjectPool<T>` 或 `com.dories.reference` 的 `ReferencePool`。
- **坑**：借出时（`OnEnable`）完全重置状态；回收时（`OnDisable`）清空引用、停协程、退订事件；池化物体不销毁，它持有的 `AssetRef` 不能等 `OnDestroy`。

### 空间分区 Spatial Partition
- **已有**：物理引擎的宽相位、NavMesh。
- **要补**：不走物理的大量对象邻近查询（RTS 单位、弹幕、AI 感知），均匀网格最常用；格子大小约等于常用查询半径，对象移动后更新格子。
