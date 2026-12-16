# 示例片段

照着写。命名空间 `Game.*` 换成项目的；`cfg.*` 是 Luban 生成的类型，字段名以项目生成代码为准。

## 1. Luban 静态入口（Game.Config / Extensions/Cfg.cs）

```csharp
using System;
using Luban;

namespace Game.Config
{
    /// <summary>
    /// Luban 配置的静态入口：<c>Cfg.Tables.TbEnemy.Get(id)</c>。
    /// </summary>
    /// <remarks>
    /// 不包成服务：Luban 是定死的选型，业务直接用生成类型，多包一层挡不住任何变化。
    /// 只读、全局，不违反"禁止单例"。只能由热更入口调用 Initialize。
    /// </remarks>
    public static class Cfg
    {
        private static cfg.Tables _tables;

        /// <summary>
        /// 重载配置后触发，首次加载不触发。
        /// </summary>
        public static event Action Reloaded;

        /// <summary>
        /// 全部配置表。加载前访问抛出异常。
        /// </summary>
        public static cfg.Tables Tables => _tables
            ?? throw new InvalidOperationException("Luban 配置尚未加载：Cfg.Initialize 必须在热更入口、任何业务代码之前调用。");

        /// <summary>
        /// 首次加载。清空上一次运行残留的监听者（编辑器关闭 Domain Reload 时静态字段不会重置）。
        /// </summary>
        /// <param name="loader">按文件名返回 Luban 数据。</param>
        public static void Initialize(Func<string, ByteBuf> loader)
        {
            Reloaded = null;
            _tables = new cfg.Tables(loader);
        }

        /// <summary>
        /// 运行时重载。加载成功后才替换，失败时保留旧配置。
        /// </summary>
        /// <param name="loader">按文件名返回 Luban 数据。</param>
        public static void Reload(Func<string, ByteBuf> loader)
        {
            _tables = new cfg.Tables(loader);
            Reloaded?.Invoke();
        }
    }
}
```

## 2. 启动器（AOT，Game.Launcher）

```csharp
using System;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Dories.YooAssetSystem.Runtime.Patch;
using GameFramework.Runtime.GameBase;
using HybridCLR;
using UnityEngine;

namespace Game.Launcher
{
    /// <summary>
    /// 启动场景脚本：补丁 → 补充元数据 → 加载热更 DLL → 反射调用热更入口。改了只能重新出包，保持最小。
    /// </summary>
    public sealed class Launcher : MonoBehaviour
    {
        private const string DllRoot = "Assets/_Project/Res/HotUpdateDlls";

        // 来自 AOTGenericReferences.cs 的 PatchedAOTAssemblyList
        private static readonly string[] MetadataDlls = { "mscorlib.dll", "System.dll", "System.Core.dll", "UniTask.dll" };

        // 按依赖顺序
        private static readonly string[] HotUpdateDlls = { "Game.Config.dll", "Game.Gameplay.dll", "Game.UI.dll", "Game.Bootstrap.dll" };

        private void Start()
        {
            StartAsync().Forget();
        }

        private async UniTaskVoid StartAsync()
        {
            try
            {
                // 要确认下载时传第二个参数，见 framework-api.md「启动与补丁」
                await GameEntry.Patch.StartPatchAsync(destroyCancellationToken);
            }
            catch (PatchFailedException e)
            {
                // 失败界面、重试属于项目：重试就是再调用一次 StartPatchAsync
                Debug.LogError($"Patch failed: {e.Message}");
                return;
            }

            GameEntry.Asset.SetDefaultPackage("DefaultPackage");

            foreach (var dll in MetadataDlls)
            {
                var bytes = await LoadDllAsync(dll);
                RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
            }

            Assembly entryAssembly = null;
            foreach (var dll in HotUpdateDlls)
            {
#if UNITY_EDITOR
                // 编辑器里热更程序集已由 Unity 加载，再 Load 会重复
                var name = dll.Replace(".dll", "");
                var assembly = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == name);
#else
                var assembly = Assembly.Load(await LoadDllAsync(dll));
#endif
                entryAssembly = assembly;
            }

            entryAssembly.GetType("Game.Bootstrap.GameMain").GetMethod("Run").Invoke(null, null);
        }

        private async UniTask<byte[]> LoadDllAsync(string dll)
        {
            var location = $"{DllRoot}/{dll}.bytes";
            var bytes = await GameEntry.Asset.LoadRawFileBytesAsync(location);
            GameEntry.Asset.UnloadRawFile(location);
            return bytes ?? throw new InvalidOperationException($"加载失败: {location}");
        }
    }
}
```

## 3. 热更入口与流程（热更，Game.Bootstrap）

```csharp
using System;
using System.Collections.Generic;
using System.Threading;
using Game.Config;
using GameFramework.Runtime.GameBase;
using Luban;
using UnityEngine;
using UnityHFSM;

namespace Game.Bootstrap
{
    /// <summary>
    /// 热更入口：由 Launcher 反射调用 Run，初始化配置，建流程状态机并每帧驱动。
    /// </summary>
    public sealed class GameMain : MonoBehaviour
    {
        private const string ConfigRoot = "Assets/_Project/Res/Config";

        private StateMachine _flow;

        /// <summary>
        /// 热更世界的唯一入口。改名或改签名要同步改 Launcher。
        /// </summary>
        public static void Run()
        {
            var go = new GameObject(nameof(GameMain));
            DontDestroyOnLoad(go);
            go.AddComponent<GameMain>();
        }

        private void Awake()
        {
            // 补丁已完成、文件都在本地，启动期同步加载可以接受
            Cfg.Initialize(LoadConfig);

            var battle = new BattleState();
            _flow = new StateMachine();
            _flow.AddState("Login", new LoginState());
            _flow.AddState("Lobby", new LobbyState(_flow, battle));
            _flow.AddState("Battle", battle);
            _flow.SetStartState("Login");
            _flow.Init();
        }

        private void Update() => _flow.OnLogic();

        private void OnDestroy() => _flow?.OnExit();

        private ByteBuf LoadConfig(string file)
        {
            var location = $"{ConfigRoot}/{file}.bytes";
            var data = GameEntry.Asset.LoadAssetSync<TextAsset>(location)
                ?? throw new InvalidOperationException($"配置加载失败: {location}");
            using (data)
                return new ByteBuf(data.Asset.bytes);
        }
    }

    /// <summary>
    /// 流程状态基类：本流程拿到的东西登记到 Own，退出时逆序释放；退出即取消本流程发起的异步。
    /// </summary>
    public abstract class FlowState : StateBase
    {
        private readonly List<IDisposable> _owned = new();
        private CancellationTokenSource _exitCts;

        protected FlowState() : base(needsExitTime: false)
        {
        }

        /// <summary>
        /// 离开本流程时取消。
        /// </summary>
        protected CancellationToken ExitToken => _exitCts.Token;

        public override void OnEnter()
        {
            _exitCts = new CancellationTokenSource();
        }

        public override void OnExit()
        {
            _exitCts.Cancel();
            _exitCts.Dispose();
            for (var i = _owned.Count - 1; i >= 0; i--)
                _owned[i].Dispose();
            _owned.Clear();
        }

        /// <summary>
        /// 把东西交给本流程管理，离开时释放。
        /// </summary>
        protected T Own<T>(T disposable) where T : class, IDisposable
        {
            if (disposable != null)
                _owned.Add(disposable);
            return disposable;
        }
    }
}
```

`LoginState`、`LobbyState` 写法同下面的 `BattleState`。大厅切到对战：`_battle.Prepare(levelId); _flow.RequestStateChange("Battle");`（状态里的 `fsm` 字段只是时序接口，不能切状态，所以根状态机和 `BattleState` 都从构造函数传给大厅）。

对战流程：进入只做编排，数据从上一个流程强类型传入。

```csharp
public sealed class BattleState : FlowState
{
    private int _levelId;

    /// <summary>
    /// 切到对战前由大厅调用。
    /// </summary>
    public void Prepare(int levelId) => _levelId = levelId;

    public override void OnEnter()
    {
        base.OnEnter();
        EnterAsync(ExitToken).Forget();
    }

    public override void OnExit()
    {
        GameEntry.ObjectPool.ReleasePool(Cfg.Tables.TbLevel.Get(_levelId).EnemyPrefab);
        // 释放本流程打开过的界面；要保留加载幕布就传 typeof(LoadingPanel)
        GameEntry.UI.ReleaseAllPanels();
        base.OnExit();
    }

    private async UniTaskVoid EnterAsync(CancellationToken ct)
    {
        var level = Cfg.Tables.TbLevel.Get(_levelId);
        // 服务先于场景：场景物体会在 Awake / OnEnable 里用到这些
        Own(new BattleRules(level));
        Own(await GameEntry.Asset.LoadAssetAsync<AudioClip>(level.Bgm));
        await GameEntry.ObjectPool.PrewarmAsync(level.EnemyPrefab, 20);
        if (ct.IsCancellationRequested)
            return;                       // 加载中被切走

        await GameEntry.Asset.LoadSceneAsync(level.Scene);
        if (ct.IsCancellationRequested)
            return;

        await GameEntry.UI.OpenPanelAsyncUniTask(typeof(BattleHudPanel), UIGroup.Main);
    }
}
```

## 4. 配置 id + 对象池 + 事件：敌人

```csharp
/// <summary>
/// 跨系统事件。继承 GameEvent（class）：热更代码共享 AOT 里预留的泛型实例。
/// </summary>
public sealed class EnemyKilled : GameEvent
{
    public int EnemyId;
    public Vector3 Position;
}

/// <summary>
/// 敌人实例。模式：类型对象 + 享元（配置）、对象池、观察者。
/// </summary>
[RequireComponent(typeof(Health))]
public sealed class Enemy : MonoBehaviour
{
    private cfg.enemy.Enemy _config;
    private Health _health;
    private EventEntity _events;
    private Transform _target;

    /// <summary>
    /// 从池里借出后由生成器调用。
    /// </summary>
    public void Setup(cfg.enemy.Enemy config, Transform target, EventEntity events)
    {
        _config = config;
        _target = target;
        _events = events;
        _health.Init(config.MaxHp);
    }

    private void Awake() => _health = GetComponent<Health>();

    // 借出时触发；运行时状态由紧接着调用的 Setup 全部重置（漏一个字段就会出现"上一个敌人的残留"）
    private void OnEnable() => _health.Died += OnDied;

    // 回收：退订、清空引用
    private void OnDisable()
    {
        _health.Died -= OnDied;
        _target = null;
        _events = null;
    }

    private void OnDied(Health health)
    {
        GameEntry.Audio.PlaySoundAtAsync(_config.DeathSfx, transform.position).Forget();
        _events.Publish(new EnemyKilled { EnemyId = _config.Id, Position = transform.position });
        GameEntry.ObjectPool.Despawn(gameObject);
    }
}
```

```csharp
/// <summary>
/// 按间隔从对象池生成敌人。生成哪些由 TbEnemy 的 id 决定，预制体地址来自配置。
/// </summary>
public sealed class EnemySpawner : MonoBehaviour
{
    [Tooltip("TbEnemy 中的 id。")]
    [SerializeField] private int[] _enemyIds;
    [SerializeField] private Transform _target;
    [SerializeField] private float _interval = 2f;

    private cfg.enemy.Enemy[] _configs;
    private EventEntity _events;
    private float _timer;

    /// <summary>
    /// 由对战流程在场景加载后调用，传入本场景需要的依赖。
    /// </summary>
    public void Bind(EventEntity events) => _events = events;

    private void Awake() => ResolveConfigs();     // id 配错在这里立刻报错

    private void OnEnable() => Cfg.Reloaded += ResolveConfigs;

    private void OnDisable() => Cfg.Reloaded -= ResolveConfigs;

    private void ResolveConfigs()
    {
        _configs = new cfg.enemy.Enemy[_enemyIds.Length];
        for (var i = 0; i < _enemyIds.Length; i++)
            _configs[i] = Cfg.Tables.TbEnemy.Get(_enemyIds[i]);
    }

    private void Update()
    {
        _timer += Time.deltaTime;
        if (_timer < _interval || _configs.Length == 0)
            return;
        _timer = 0f;
        SpawnAsync(_configs[Random.Range(0, _configs.Length)]).Forget();
    }

    private async UniTaskVoid SpawnAsync(cfg.enemy.Enemy config)
    {
        var go = await GameEntry.ObjectPool.SpawnAsync(config.Prefab, transform.position, Quaternion.identity);
        if (go != null)
            go.GetComponent<Enemy>().Setup(config, _target, _events);
    }
}
```

## 5. AssetRef 的所有者

```csharp
// 跟随物体：字段持有，OnDestroy 释放；换图先释放旧的
public sealed class ItemIcon : MonoBehaviour
{
    [SerializeField] private Image _image;
    private AssetRef<Sprite> _sprite;

    public async UniTaskVoid ShowAsync(string address)
    {
        var next = await GameEntry.Asset.LoadAssetAsync<Sprite>(address);
        if (this == null)
        {
            next?.Dispose();        // 等待期间已销毁：退还刚拿到的引用
            return;
        }
        _sprite?.Dispose();
        _sprite = next;
        _image.sprite = next?.Asset;
    }

    private void OnDestroy() => _sprite?.Dispose();
}

// 池化物体：不会销毁，在 OnDisable（回收）时释放
private void OnDisable()
{
    _sprite?.Dispose();
    _sprite = null;
}

// 跟随流程：交给 FlowState.Own，离开流程时释放
Own(await GameEntry.Asset.LoadAssetAsync<AudioClip>(level.Bgm));
```

## 6. 事件驱动的 UI

```csharp
/// <summary>
/// 血条：所属关系，订阅组件的 C# event，回调里直接刷新（Image 自己会合并重建）。
/// </summary>
public sealed class HealthBarView : MonoBehaviour
{
    [SerializeField] private Health _health;
    [SerializeField] private Image _fill;

    private void OnEnable()
    {
        _health.Changed += OnChanged;
        OnChanged(_health.Current, _health.Max);
    }

    private void OnDisable() => _health.Changed -= OnChanged;

    private void OnChanged(int current, int max) => _fill.fillAmount = max > 0 ? (float)current / max : 0f;
}

/// <summary>
/// 分数：跨系统，订阅 EventEntity；DisposeOnDestroy(this) 随物体销毁退订。TMP 用 SetText 不分配。
/// </summary>
public sealed class ScorePanel : UIPanelEntity
{
    [SerializeField] private TMP_Text _label;
    private int _score;

    protected override void OnCreate(object userData)
    {
        var events = (EventEntity)userData;
        events.Subscribe<EnemyKilled>(_ => _label.SetText("Score: {0}", ++_score)).DisposeOnDestroy(this);
    }
}

// 打开界面：加载失败拿到 null，要判空
var panel = await GameEntry.UI.OpenPanelAsyncUniTask(typeof(ScorePanel), UIGroup.Main, events);
if (panel == null)
    return;
```

只有刷新很贵（背包、排行榜整表重建）时才延后：数据变化只设脏，由一个地方在帧末统一重建一次；不要每个组件各写 `LateUpdate` 检查脏标记。

## 7. 数据驱动行为：Luban 多态效果 + 执行器

```xml
<!-- Luban/Defines/ability.xml -->
<bean name="Effect">
    <bean name="DamageEffect"><var name="amount" type="int"/></bean>
    <bean name="PlaySoundEffect"><var name="sound" type="string#path=unity"/></bean>
    <bean name="SpawnProjectileEffect">
        <var name="projectile_id" type="int#ref=projectile.TbProjectile"/>
        <var name="on_hit" type="list,Effect"/>
    </bean>
</bean>
<table name="TbAbility" value="Ability" input="ability.xlsx"/>
```

（校验器、多态 bean 的写法以项目所用 Luban 版本为准。）

```csharp
/// <summary>
/// 效果执行器基类。模式：子类沙箱，系统调用收敛在这里，子类只写规则。
/// </summary>
public abstract class EffectHandler<TEffect> : IEffectHandler where TEffect : cfg.ability.Effect
{
    public void Execute(cfg.ability.Effect effect, EffectContext ctx) => Execute((TEffect)effect, ctx);

    protected abstract void Execute(TEffect effect, EffectContext ctx);

    protected void PlaySound(string address, Vector3 at) => GameEntry.Audio.PlaySoundAtAsync(address, at).Forget();
}

public sealed class DamageEffectHandler : EffectHandler<cfg.ability.DamageEffect>
{
    protected override void Execute(cfg.ability.DamageEffect effect, EffectContext ctx) => ctx.Target.TakeDamage(effect.Amount);
}
```

新增效果：xml 加子 bean → 写一个 `EffectHandler<T>` 子类 → 在执行器的分派表（按 `effect.GetType()`）里注册。策划改表就能组合出新技能。

## 8. 改造前后对比：商店

改造前：

```csharp
public class ShopItemButton : MonoBehaviour
{
    public string itemId;
    public int price = 100;                                            // 数值写在场景物体上

    private void Start() => GetComponent<Button>().onClick.AddListener(Buy);   // 只加不减

    private void Buy()
    {
        if (GameManager.Instance.gold >= price)                         // 单例 + public 字段
        {
            GameManager.Instance.gold -= price;
            GameObject.Find("Player").GetComponent<Inventory>().items.Add(itemId);    // Find
            AudioManager.Instance.PlaySfx("buy");                       // 按名字找资源
            FindObjectOfType<AchievementSystem>().OnItemBought(itemId); // 商店要认识成就系统
        }
    }
}
```

改造后：

```csharp
/// <summary>
/// 钱包：纯 C#，可单元测试；由登录流程创建（属于"登录到登出"），不是全局单例。
/// </summary>
public sealed class Wallet
{
    public Wallet(int gold) => Gold = gold;

    public int Gold { get; private set; }

    public event Action<int> GoldChanged;

    public bool TrySpend(int amount)
    {
        if (amount < 0 || Gold < amount)
            return false;
        Gold -= amount;
        GoldChanged?.Invoke(Gold);
        return true;
    }
}

public sealed class ItemPurchased : GameEvent
{
    public int ShopItemId;
    public int ItemId;
}

/// <summary>
/// 商品按钮：检查、扣钱、发事件。背包、成就各自订阅 ItemPurchased，商店不认识它们。
/// </summary>
[RequireComponent(typeof(Button))]
public sealed class ShopItemButton : MonoBehaviour
{
    [Tooltip("TbShopItem 中的 id。")]
    [SerializeField] private int _shopItemId;

    private cfg.shop.ShopItem _item;
    private Button _button;
    private Wallet _wallet;
    private EventEntity _events;

    /// <summary>
    /// 由商店界面在打开时传入依赖。
    /// </summary>
    public void Bind(Wallet wallet, EventEntity events)
    {
        _wallet = wallet;
        _events = events;
    }

    private void Awake()
    {
        _button = GetComponent<Button>();
        _item = Cfg.Tables.TbShopItem.Get(_shopItemId);
    }

    private void OnEnable() => _button.onClick.AddListener(Buy);

    private void OnDisable() => _button.onClick.RemoveListener(Buy);

    private void Buy()
    {
        if (!_wallet.TrySpend(_item.Price))
            return;
        GameEntry.Audio.PlaySoundAsync(_item.PurchaseSfx).Forget();     // 表里填资源地址
        _events.Publish(new ItemPurchased { ShopItemId = _item.Id, ItemId = _item.ItemId });
    }
}
```

改造步骤（每步都能编译运行）：建 `Wallet`，`GameManager.gold` 暂时转发到它 → 金币文本改为订阅 `GoldChanged`，删掉轮询 → 建 `ItemPurchased`，背包和成就改为订阅 → 按钮改成 `TrySpend` + `Publish`，删 `Find` → 价格迁到 Luban `TbShopItem`，按钮只留 id → `GameManager.Instance` 标 `[Obsolete]`，调用点清完后删除。

## 9. 纯 C# 逻辑的 EditMode 测试

```csharp
public class WalletTests
{
    [Test]
    public void TrySpend_NotEnough_KeepsGoldAndDoesNotNotify()
    {
        var wallet = new Wallet(50);
        var notified = false;
        wallet.GoldChanged += _ => notified = true;

        Assert.IsFalse(wallet.TrySpend(100));
        Assert.AreEqual(50, wallet.Gold);
        Assert.IsFalse(notified);
    }
}
```
