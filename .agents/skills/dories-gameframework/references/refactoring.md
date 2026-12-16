# 老项目改造

第一原则：**项目必须一直能跑。** 不做大重写，每一步都是可单独提交、可回滚的小改动。

## 一、摸底（1–2 天）

> 老项目还没接 HybridCLR 时，先完成"程序集划分 + 启动器 + 热更入口"（`architecture.md` 第二、三节），再按下表改造；否则每改一处都要重新考虑它将来在 AOT 还是热更。

1. **跑通构建、记录基线**：真机 Profiler 截图帧时间、GC Alloc、内存。之后每一步都和它比。
2. 列出单例：`grep -rn "static.*Instance" Assets/`
3. 列出热更隐患：`grep -rnE "RuntimeInitializeOnLoadMethod|DefaultExecutionOrder" Assets/_Project/Scripts/`，以及 `Resources/`、Build Settings 场景里挂着的业务脚本。
4. 列出全局查找：`grep -rnE "GameObject\.Find|FindObjectOfType|FindObjectsOfType|SendMessage" Assets/`
5. 找大类：`find Assets -name "*.cs" -exec wc -l {} + | sort -rn | head -20`，超过 1000 行的是重点。
6. 画依赖图：哪些单例互相引用，初始化顺序靠什么保证。

## 二、改造顺序（由低风险到高风险）

| 阶段 | 做什么 | 风险 |
|---|---|---|
| 0 | 装 skill / 写 CLAUDE.md，**新代码**按新规范写 | 无 |
| 1 | 目录整理：自有内容移入 `_Project/`（在 Unity 里移动，保留 .meta 和 GUID） | 低 |
| 2 | 接入 GameEntry 预制体；自写的资源、对象池、音频、存档管理器改为转发到 `GameEntry.*`（外部调用暂不动） | 低 |
| 3 | 流程改成 UnityHFSM 状态机，各管理器的初始化和清理挪到对应流程的进入 / 退出 | 低 |
| 4 | 逐个把 `Find*` 换成 `[SerializeField]`、传参或 `GameEntry.*` | 低 |
| 5 | 把"A 系统直接调 B 系统"的通知改成事件 | 中 |
| 6 | 频繁生成的物体改用 `GameEntry.ObjectPool` | 中 |
| 7 | 硬编码数值、ScriptableObject 配置迁到 Luban（MonoBehaviour 只留 id） | 中 |
| 8 | 拆大类：先抽纯 C# 逻辑类，再拆组件 | 中高 |
| 9 | 划分 asmdef，修掉反向依赖 | 高 |

每个阶段结束都回到基线对比一次。

## 三、坏味道 → 改法

| 坏味道 | 背后的问题 | 改法 |
|---|---|---|
| `GameManager.Instance.player.inventory.Add()` | 单例 + 链式访问 | 传入 `IInventory`，或发 `ItemPicked` 事件 |
| `Update()` 里 `if (hp != lastHp) RefreshUI()` | 轮询 | `Health.Changed` 事件，回调里直接刷新 |
| `switch (enemyType)` 遍布各处 | 种类是代码不是数据 | Luban `TbEnemy`（类型对象） |
| 一个技能一个类，重复写特效 / 音效 / 伤害 | 行为没数据化 | Luban 多态效果 + 执行器（子类沙箱） |
| 3000 行 `PlayerController`，`bool isJumping, isAttacking...` | 隐式状态机 | 显式状态机（UnityHFSM / 纯 C#） |
| `Instantiate(bullet)` / `Destroy(bullet, 2f)` | 分配 + GC | `GameEntry.ObjectPool.SpawnAsync` / `Despawn` |
| `Resources.Load` / 自己包的 AssetBundle 管理器 | 加载与释放靠约定配对 | `GameEntry.Asset.LoadAssetAsync` 拿 `AssetRef`，所有者负责 `Dispose` |
| 按地址 `Unload(address)` 成对调用 | 多释放会扣掉别人的引用 | 持有 `AssetRef`，谁拿到谁释放 |
| `Input.GetKeyDown` 散落在角色、UI、相机里 | 输入与行为耦合 | 输入层 → 命令 → 角色 |
| 技能类直接调 `AudioManager.Instance`、`UIManager.Instance` | 每个子类耦合所有系统 | 子类沙箱，系统调用收敛到基类 |
| 场景加载后 `FindObjectOfType<LevelManager>()` | 初始化顺序靠运气 | 流程在加载场景前准备好，场景物体从流程拿 |
| `BattleManager.Instance` 跨场景常驻，下一场还带着上一场的数据 | 服务没有生命周期 | 改为对战流程创建、退出时释放 |
| 切场景时到处手写 `Reset()`、`Clear()` | 清理散落、容易漏 | 登记到流程的可释放集合，退出时统一逆序释放 |
| 热更代码用 `RuntimeInitializeOnLoadMethod` | 真机不执行 | 在热更入口显式调用 |
| 依赖 Script Execution Order | 热更脚本上不可靠 | 由一个驱动者按顺序调用 |
| 挂热更脚本的预制体在 `Resources/` 或打包场景里 | 真机 Missing Script | 移到 `Res/`，DLL 加载后再加载 |
| 每帧 `FindObjectsOfType<Enemy>()` 再算距离 | O(n) 查找 + 分配 | 注册表 + 空间分区 |
| UI 每帧 `text = "Gold: " + gold` | 每帧分配 + Canvas 重建 | 事件回调里 `SetText("Gold: {0}", gold)` |

## 四、单例迁移的"绞杀者"手法

不要一次删掉单例，分三步，每步都能编译运行：

```csharp
// 第 1 步：单例内部改为转发到新的实现，行为不变
public class AudioManager : MonoBehaviour
{
    [System.Obsolete("改用 GameEntry.Audio")]
    public static AudioManager Instance { get; private set; }

    public void PlaySfx(string address) => GameEntry.Audio.PlaySoundAsync(address).Forget();
}

// 第 2 步：新代码一律用 GameEntry.Audio；[Obsolete] 让旧调用点出现编译警告，逐个清理
// 第 3 步：警告清零后删除 Instance 和 AudioManager
```

游戏自己的有状态单例（`GameManager.gold`）同理：先建纯 C# 的 `Wallet`，由登录流程创建（它属于"登录到登出"），`GameManager.gold` 暂时转发到它；调用点清完再删。完整前后对比见 `examples.md` 的"商店改造"。

## 五、让 AI 参与改造

任务要小而具体，一次只做上表的一行：

> 把 `Assets/_Project/Scripts/Gameplay/Enemies/EnemySpawner.cs` 里的 `Instantiate/Destroy` 改成 `GameEntry.ObjectPool`。不要改其他文件的行为。改完列出所有调用点的变化。

而不是"帮我重构整个项目"。
