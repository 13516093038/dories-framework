# 代码规范

## 一、命名

| 元素 | 规则 | 例子 |
|---|---|---|
| 类 / 结构 / 枚举 / 方法 / 属性 / 事件 | PascalCase | `EnemyController`、`TakeDamage()`、`MaxHealth`、`Died` |
| 接口 | `I` + PascalCase | `IDamageable` |
| 私有字段 | `_camelCase` | `_currentHealth` |
| 序列化私有字段 | `[SerializeField] private` + `_camelCase` | `[SerializeField] private float _moveSpeed;` |
| 常量 / static readonly | PascalCase | `MaxEnemies` |
| 局部变量 / 参数 | camelCase | `damageAmount` |
| 事件 | 过去式 | `Died`、`HealthChanged` |
| 跨系统事件消息 | 名词 + 过去式或 `Event` 后缀 | `EnemyKilled`、`ItemPurchasedEvent` |
| 布尔 | `is/has/can` 开头 | `isGrounded`、`CanAttack` |

## 二、注释

XML 文档注释一律多行式：

```csharp
/// <summary>
/// 对目标造成伤害，返回实际扣除的血量。
/// </summary>
/// <param name="amount">原始伤害值。</param>
public int TakeDamage(int amount)
```

- 不写单行 `/// <summary>xxx</summary>`。
- 公共 API、`[SerializeField]` 字段（配合 `[Tooltip]`；填配置 id 的写明是哪张表）必须有注释。
- 注释写"为什么"，不复述代码。用到书中模式时在类注释写明：`/// 模式：对象池。`

## 三、MonoBehaviour

| 方法 | 做什么 | 不做什么 |
|---|---|---|
| `Awake` | 取自身组件、解析配置 id、初始化自身字段 | 访问其他场景对象；使用 `GameEntry.*`（可能还没就绪） |
| `OnEnable` | 订阅事件、注册；池化物体重置状态、取流程级服务 | |
| `Start` | 访问其他场景对象、使用 `GameEntry.*` | |
| `OnDisable` | 与 `OnEnable` 一一对应地退订、注销；池化物体清空引用 | |
| `OnDestroy` | 释放 `AssetRef`、取消异步 | |

1. 一个 MonoBehaviour 只做一件事，超过 300 行或有 3 个以上不相关职责就拆（组件模式）。按领域拆（`Health`、`Mover`、`Attacker`），不按阶段拆（`EnemyInit`、`EnemyUpdate`）。
2. MonoBehaviour 是壳，逻辑放纯 C# 类，可单元测试。
3. 字段不 `public`，用 `[SerializeField] private` + 只读属性暴露。组件依赖用 `[RequireComponent]` + `Awake` 里 `GetComponent` 缓存，或 `[SerializeField]` 拖拽。
4. 运行时禁止 `GameObject.Find*`、`FindObjectOfType` / `FindObjectsByType`、`SendMessage`、`Invoke("方法名")`、`Resources.Load`。
5. 禁止新增 `static Instance` 单例。
6. 空 `Update` 删掉。

## 四、事件与通信

```csharp
// 组件级：C# event
public event Action<int, int> HealthChanged;   // (current, max)

// 跨系统：com.dories.event，事件继承 GameEvent（class）
_events.Publish(new EnemyKilled { EnemyId = config.Id, Position = transform.position });
_events.Subscribe<EnemyKilled>(OnEnemyKilled).DisposeOnDestroy(this);
```

- `UnityEvent` 只用于需要在 Inspector 里配置响应的地方（按钮、过场）。不用字符串做事件名。
- 事件处理里不要同步地再发同类事件（容易循环）。在别人的遍历或回调中途发出的通知用 `Enqueue`，下一帧派发。
- 订阅和退订成对：`EventEntity.Subscribe` 的句柄用 `.DisposeOnDestroy(this)` 或在 `OnDisable` 里 `Dispose`；C# event 在相邻的 `OnEnable` / `OnDisable` 里 `+=` / `-=`。

## 五、序列化与数据

1. 配置数据 → Luban 表，通过 `Cfg.Tables` 访问。
2. MonoBehaviour 只序列化配置 id，`Awake` 里解析成单条配置并缓存；支持改表重载的系统监听 `Cfg.Reloaded` 重新解析。
3. 运行时可变的值复制到实例字段。
4. 生成代码不手改；便捷方法写 partial / 扩展方法。
5. 字段重命名用 `[FormerlySerializedAs("oldName")]`。
6. 枚举优先在 Luban 中定义；序列化过的枚举不能调整已有成员顺序，新成员追加在末尾并显式赋值。

## 六、性能底线

| 不要 | 要 |
|---|---|
| `Update` 里 `GetComponent` | `Awake` 缓存 |
| 热路径 `new List<>()` / LINQ / 字符串拼接 / 捕获变量的 lambda | 复用集合；`StringBuilder`；TMP `SetText("{0}", v)`；非热路径再用 LINQ |
| 频繁 `Instantiate` / `Destroy` | `GameEntry.ObjectPool` |
| 每帧 `Camera.main` | 缓存 |
| `tag == "Enemy"` | `CompareTag("Enemy")` |
| 每帧 `Physics.OverlapSphere` | `OverlapSphereNonAlloc` 或空间分区 |
| `Debug.Log` 留在热路径 | `Dories.Logging` 的 `Log.Debug`，或 `[Conditional]` 包装 |
| UI 每帧刷新文本 | 数据变化时在事件回调里直接刷新 |
| 每个组件写 `LateUpdate` 检查 `_isDirty` | 只有刷新很贵（重建列表）时才用脏标记，由一个地方集中刷新 |
| 每次用到配置都查表 | `Awake` 里解析成配置对象并缓存 |

## 七、异步

- 用 UniTask。所有异步方法接受 `CancellationToken`，MonoBehaviour 里传 `destroyCancellationToken`。
- 不写 `async void`。生命周期入口要等待时：

```csharp
private void Start()
{
    InitializeAsync(destroyCancellationToken).Forget();
}

private async UniTaskVoid InitializeAsync(CancellationToken ct)
{
    var iconRef = await GameEntry.Asset.LoadAssetAsync<Sprite>(_iconAddress);
    if (ct.IsCancellationRequested)
    {
        iconRef?.Dispose();      // 等待期间物体已销毁：退还刚拿到的引用
        return;
    }
    _iconRef = iconRef;
}
```

- 不写 `IEnumerator Start()` 协程；协程只用于简单的表现时序。

## 八、热更代码

1. 热更程序集禁止 `[RuntimeInitializeOnLoadMethod]`，初始化只走热更入口。
2. 不依赖 `[DefaultExecutionOrder]`；需要顺序时由一个驱动者按顺序调用。
3. 挂热更脚本的预制体 / 场景只走资源系统加载。
4. 热更代码在解释器里执行，性能底线更严格；计算密集的算法经 Profiler 确认后才考虑移到 AOT（从此不能热修，要记录）。
5. 新用到 AOT 泛型组合或第三方库 API 后，打包前执行 `HybridCLR/Generate/All`。

## 九、提交前自检

- [ ] 新增依赖符合 asmdef 方向，AOT 没有引用热更
- [ ] 每个 `+=` 有 `-=`，每个 `Subscribe` 的句柄会被 `Dispose`（`DisposeOnDestroy` 或手动）
- [ ] 每个 `AssetRef` 有所有者并会被 `Dispose`
- [ ] 没有新增单例、`Find*`、字符串事件
- [ ] 公共 API 有多行式 XML 注释
- [ ] 改了序列化字段名的加了 `FormerlySerializedAs`
- [ ] 热路径没有分配（Profiler 的 GC Alloc 为 0）
- [ ] 热更代码没有 `RuntimeInitializeOnLoadMethod`、没有依赖执行顺序特性
- [ ] 改了 Luban 表结构的，生成代码与数据一起提交
