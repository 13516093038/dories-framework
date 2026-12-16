# 框架 API

各系统怎么调用、会抛什么、容易踩的坑。签名以源码为准，异步接口在装了 UniTask 时返回 `UniTask`，否则返回 `Task`。

## GameEntry

场景里放 `Prefabs/GameEntry.prefab`（跨场景常驻，重复的会被销毁）。各系统是它的子节点，`Awake` 时赋给静态属性，`OnDestroy` 时清空：

| 属性 | 类型 | 需要的包 |
| --- | --- | --- |
| `GameEntry.UI` | `UISystem` | 内置 |
| `GameEntry.Asset` / `GameEntry.Patch` | `AssetLoaderEntity` / `PatchEntity` | YooAsset + `com.dories.yooassetsystem` |
| `GameEntry.ObjectPool` | `GameObjectPoolEntity` | `com.dories.objectpool` |
| `GameEntry.Audio` | `AudioEntity` | `com.dories.audio` |
| `GameEntry.Storage` | `StorageEntity` | `com.dories.storage` |
| `GameEntry.GameProfileInfo` | `IGameProfileInfo` | 内置 |

- 包不存在时属性不会编译出来（`#if DORIES_XXX_SUPPORT`）。预制体只带 UI 节点：ObjectPool / Audio / Storage 装包后在 GameEntry Inspector 点「添加」生成子节点，没有节点则属性为 null。
- Unity 保证同次加载中所有 `Awake` 先于任何 `Start`：在自己脚本的 `Start` 里使用 `GameEntry.*` 是安全的，`Awake` 里不要用。
- GameEntry Inspector 上的帧率和时间缩放会在 `Awake` 和运行时修改 Inspector 时写入 `Application.targetFrameRate` / `Time.timeScale`（时间缩放用于测试）。

## 启动与补丁

用 `StartPatchAsync`（`com.dories.yooassetsystem` 2.1.0+）：

```csharp
public sealed class GameLauncher : MonoBehaviour
{
    private void Start()
    {
        StartAsync().Forget();
    }

    private async UniTaskVoid StartAsync()
    {
        try
        {
            await GameEntry.Patch.StartPatchAsync(destroyCancellationToken, ConfirmDownloadAsync);
        }
        catch (PatchFailedException e)
        {
            // 失败界面、重试属于项目：重试就是再调用一次 StartPatchAsync
            Debug.LogError($"Patch failed: {e.Message}");
            return;
        }

        GameEntry.Asset.SetDefaultPackage("DefaultPackage");
        // UISystem 勾了 Auto Init 时已初始化
        if (!GameEntry.UI.IsInit)
            GameEntry.UI.Init();
        // 接入 HybridCLR 时：在这里加载补充元数据和热更 DLL，再反射调用热更入口，见 architecture.md
    }

    // 有文件要下载时才调用：返回 true 开始下载，false 时 StartPatchAsync 抛 OperationCanceledException
    private UniTask<bool> ConfirmDownloadAsync(PatchDownloader downloader, CancellationToken ct)
    {
        downloader.SetAllDownloadProgressChanged(args => Debug.Log($"{args.CurrentDownloadCount}/{args.TotalDownloadCount}"));
        Debug.Log($"Need download {downloader.GetAllNeedDownloadSize()} bytes");
        return UniTask.FromResult(true); // 换成项目自己的确认弹窗
    }
}
```

- 结果只看有没有异常：只有 PatchFailed 抛 `PatchFailedException`；PatchError（如清理缓存失败）只记警告，补丁照常完成。
- 取消（`ct` 取消或确认回调返回 false）抛 `OperationCanceledException`，正在进行的下载会被 `CancelDownload` 停掉。`UniTaskVoid` 会吞掉取消异常，物体销毁时不用 catch。
- 不管怎么结束都会复位，直接再调用 `StartPatchAsync` 就是重试；进行中再调用抛 `InvalidOperationException`。
- 确认回调为 null 时直接下载；没有文件要下载时不调用。确认时下载器已构建好，可查询 `GetAllNeedDownloadSize` / `GetAllNeedDownloadCount`、订阅进度（`SetAllDownloadProgressChanged`、按包的 `DownloadProgressChangedEventArgs` 等）。确认界面、失败界面属于业务，写在项目里。
- `StartPatchAsync` 不使用 `BuildNeedUpdateListener` 和 Inspector 的 Is Auto Download；`BuildPatchComplete/Failed/ErrorListener` 设了仍会触发。旧的回调式写法（`BuildXxxListener` + `StartPatch()`）仍可用，新代码不要再用。
- 资源加载要等补丁完成、`SetDefaultPackage` 之后。
- 示例里各 `XxxTestNode.StartAsync` 就是这个写法。

## UI

- 界面 = 预制体 + 挂一个 `UIPanelEntity` 子类。生命周期用 `protected override`：`OnCreate` / `OnOpen` / `OnPopupOpen` / `OnClose` / `OnRelease`（都带 `object userData`）。被别的界面盖住时要回调就实现 `IOnCovered`。
- 地址由 UISystem Inspector 上选的 `IPanelAddressResolver` 决定。`DoriesAddressablePathResolver` 默认地址 = 类名，继承它覆写 `PackageName` / `AssetPath`。
- 分组 `UIGroup`：`Main` < `Window` < `PopUp` < `Top`；同组内用 `layerPriority` 排序。

| 要做的事 | 调用 |
| --- | --- |
| 打开 | `OpenPanelAsync<T>(group, userData, onComplete, layerPriority)`；要 await 用 `OpenPanelAsync(typeof(T), group)`（Task）或 `OpenPanelAsyncUniTask(typeof(T), group)` |
| 关闭 / 查询 | `ClosePanel<T>()`；`IsPanelOpen<T>()` |
| 释放 | `ReleasePanel<T>()`；`ReleasePanels(group)`；换场景时 `ReleaseAllPanels(typeof(LoadingPanel))` 只留指定界面 |
| 预加载 | `PreloadPanel<T>(onComplete)` / `PreloadPanelAsync<T>()` / `PreloadPanelAsyncUniTask<T>()` |
| 弹窗队列 | `AddPopUpPanel<T>(priority, group)` 若干个，然后 `StartPopupPanel()`；`RemovePopUpPanel<T>()` |

- 会抛 `InvalidOperationException` 的情况：UISystem 未 `Init` 就调用（`IsPanelOpen` 除外，返回 false）；关闭未打开的界面（先 `IsPanelOpen` 判断）；预加载已加载的界面；同一界面重复 `AddPopUpPanel`；重复 `StartPopupPanel`；弹窗队列里遇到已打开的界面。普通 `OpenPanelAsync` 重复打开不会抛，只打警告并返回同一个界面。
- 界面资源加载失败时不抛异常：打 Error 日志，打开回调和 `await` 拿到 null（先判空），之后可以重新打开；预加载失败也会回调完成；弹窗队列里某个界面加载失败会接着弹下一个。
- 关闭的界面在 Inspector 的 Auto Release 开启时，超过 Auto Release Time（默认 60 秒）自动释放。
- 界面脚本在热更程序集里时，界面预制体必须走资源系统加载（本来就是），并且在热更 DLL 加载之后才打开。

## Asset（`AssetLoaderEntity`）

```csharp
GameEntry.Asset.SetDefaultPackage("DefaultPackage");

var iconRef = await GameEntry.Asset.LoadAssetAsync<Sprite>("Assets/Res/UI/Icons/Gold.png");
if (iconRef != null)
    _image.sprite = iconRef.Asset;
// 不再需要时（通常在 OnDestroy）
iconRef?.Dispose();
```

- `LoadAssetAsync<T>(address)` / `LoadAssetAsync<T>(packageName, address)` / `LoadAssetSync<T>(...)` 返回 `AssetRef<T>`；回调重载的参数也是 `AssetRef<T>`。
- `AssetRef<T>`：`Asset`（释放后为 null）、`Location`、`IsValid`、`Dispose()`（多次调用只生效一次）。
- 同一地址的并发加载只发起一次，共用缓存和引用计数；引用计数归零时释放底层句柄。
- 加载失败返回 null，不进缓存，下次会重新加载；失败不用释放。
- 同一地址只能按一种类型加载：已按 `Texture2D` 加载的地址再按 `Sprite` 加载返回 null 并报错，不加引用计数。
- 同步加载只用于启动期或已确认在本地的小资源。
- 场景：`var scene = await GameEntry.Asset.LoadSceneAsync(location, LoadSceneMode.Single, allowSceneActivation: false)`；返回 `SceneLoadResult`（`Scene`、`Progress`、`Activate()` / `ActivateAsync()`、`WaitForActivationAsync()`、`SetAsActiveScene()`）；Additive 场景用 `UnloadScene(result)` 卸载。
- 原始文件（热更 DLL、Luban 数据）：`LoadRawFileBytesAsync(location)` / `LoadRawFileTextAsync(location)`，用完 `UnloadRawFile(location)`。

## ObjectPool（`GameObjectPoolEntity`，key = 预制体地址）

```csharp
await GameEntry.ObjectPool.PrewarmAsync(address, count: 10);        // 开局或加载界面里预热
var go = await GameEntry.ObjectPool.SpawnAsync(address, position, rotation);
if (go != null)
    go.GetComponent<Enemy>().Setup(config);
GameEntry.ObjectPool.Despawn(go);                                    // 不要 Destroy
```

- 加载失败 `SpawnAsync` 返回 null；非本池借出或已回收的对象 `Despawn` 会被忽略并告警。
- 闲置实例挂在未激活的根节点下：借出 / 回收触发 `OnEnable` / `OnDisable`，在里面重置状态、清空引用。
- `PrewarmAsync(key, count, keepAlive: true)` 的池不会被闲置释放；`ReleasePool(key)`、`ReleaseUnused()`、`ReleaseAll()` 释放预制体引用。
- `HasPool(key)` 查询是否已建池。所有接口都有可选的 `packageName`。

## Audio（`AudioEntity`）

- 音乐：`await PlayMusicAsync(location, fade, loop)`；`StopMusic(fade)`、`PauseMusic()`、`ResumeMusic()`。
- 音效：`int id = await PlaySoundAsync(location, volume, loop)`、`PlaySoundAtAsync(location, position)`；失败或超过并发上限返回 0；`StopSound(id)`、`StopAllSounds()`。
- 高频音效先 `PreloadAsync(location, keepAlive: true)`，避免首次播放卡顿。
- `SetVolume` / `GetVolume` / `SetMute` / `IsMuted`（`AudioChannel.Music` 或 `AudioChannel.Sound`）。
- `ReleaseUnusedClips()` 释放不再使用的 clip。

## Storage（`StorageEntity`）

- 键值：`Save(key, value, file)`、`Load(key, defaultValue, file)`、`TryLoad(key, out value, file)`、`HasKey`、`DeleteKey`、`GetKeys`；`file` 为空用默认文件。
- 写盘：`Flush()` / `await FlushAsync()`；启动时可 `await PreloadAsync(file)`。
- 文件：`FileExists`、`GetFiles`、`DeleteFile`、`SaveRaw` / `LoadRaw`、`CreateBackup` / `RestoreBackup`。
- 扩展：`SaveSheet` / `LoadSheet`（表格）、`SaveImage` / `LoadImage`。
- 默认序列化器是 Newtonsoft.Json；存热更类型时见 `hybridclr-luban.md` 的 AOT 泛型说明。

## 事件（`com.dories.event`，独立包）

```csharp
public sealed class GoldChanged : GameEvent                 // 必须是 class，原因见 hybridclr-luban.md
{
    public int Gold;
    public override void Clear() => Gold = 0;               // 只有 Acquire 取的实例回池时调用
}

_events.Subscribe<GoldChanged>(e => _label.SetText("{0}", e.Gold)).DisposeOnDestroy(this);
_events.Publish(new GoldChanged { Gold = 100 });            // 立即派发
_events.Enqueue(new GoldChanged { Gold = 100 });            // 下一帧派发

var e = _events.Acquire<GoldChanged>();                     // 可选：从池里取，派发完自动回池
e.Gold = 100;
_events.Enqueue(e);
```

- `EventEntity` 是 MonoBehaviour，挂在常驻对象上（例如项目自己的 GameEntry 预制体变体里加一个子节点），由项目自己的入口把引用交给使用方；GameFramework 不再提供 `GameEntry.Event`。
- 事件按精确类型匹配（订阅基类收不到子类事件）；派发中订阅 / 退订是安全的；订阅者抛异常不影响其他订阅者。
- `Enqueue` 在 `EventEntity` 下一次 Update 时派发，派发途中再排队的留到下一轮，适合在别人的遍历或回调中途发出的通知。
- `Acquire` 取的实例派发完回池，之后不要再用；订阅者不要在回调之外持有事件对象。直接 `new` 的不进池。
- `DisposeOnDestroy(this)` 依赖 `OnDestroy`，物体从未激活过时要自己 `Dispose` 句柄。
- 跨模块、互不引用时才用 `EventEntity`；模块内部的数据绑定用 C# `event`（装了 R3 也可以用 `ReactiveProperty<T>`）。仅限主线程。

## 工程配置

- GameEntry Inspector：帧率、时间缩放、Game Profile（`IGameProfileInfo` 实现）、Log Sink（`ILogSink` 实现）。UISystem Inspector：Auto Init、Auto Release、资源提供者 / 地址解析器类型。
- 这些类型选择器从 `Assets/AssemblyScanConfig.asset` 列出的程序集里找实现；实现写在业务程序集里时要把程序集加进去。
- YooAsset 收集器配置（`BundleCollectorSetting`）全工程只能有一份，由工程自己建；示例用的规则在 `Sample~/BundleCollectorConfig.xml`。
- 对象池和音频默认用 YooAsset 加载（Inspector 上的 Provider 可换）；GameEntry 预制体里已把它们连到 `AssetLoaderEntity`。
