---
name: dories-gameframework
description: >
  Uses the Dories GameFramework (com.dories.gameframework) in a Unity project:
  GameEntry static systems (UI, Asset, Patch, ObjectPool, Audio, Storage), game
  startup and patch flow, UI panels, the GameEntry prefab and the framework
  samples. Use when writing game code that touches GameEntry.*, creating or
  opening a UI panel (UIPanelEntity), writing startup, patch or login logic, or
  editing the GameEntry prefab or GameFramework itself. Triggers include
  GameEntry, UIPanelEntity, OpenPanelAsync, UISystem, 打开界面, 关闭界面, 弹窗,
  启动流程, 补丁, 热更, 对象池, 音效, 背景音乐, 存档, GameFramework.
---

# Dories GameFramework

游戏入口、UI 面板调度与安全区适配。包在 `Assets/GameFramework`（本工程是子模块）或 `Library/PackageCache/com.dories.gameframework@*`。细节以包内 `README.md` 和源码为准，这里只写怎么用和容易踩的坑。

## 框架没有的东西，不要写

- **没有流程系统**：没有 `ProcedureBase`、`GameEntry.Procedure`、`ChangeState`、`ChangeProcedure`。游戏流程由项目自己的脚本在 `Start` 里开始（同次加载里所有 `Awake` 先于 `Start`，此时 `GameEntry.*` 已就绪）。需要状态机就直接用 UnityHFSM（OpenUPM `com.inspiaaa.unityhfsm`），参考 `Sample~/ProcedureTest/Scripts/GameFlowSample.cs`。
- **没有事件系统**：没有 `GameEntry.Event`。需要事件总线就直接用 `com.dories.event` 或其它方案。
- **框架里不放业务**：补丁界面、登录、下载确认、失败重试都写在项目里，不要加进 GameFramework。

## GameEntry

场景里放 `Prefabs/GameEntry.prefab`（跨场景常驻，重复的会被销毁）。各系统是它的子节点，`Awake` 时取到静态属性：

| 属性 | 类型 | 需要的包 |
| --- | --- | --- |
| `GameEntry.UI` | `UISystem` | 内置 |
| `GameEntry.Asset` / `GameEntry.Patch` | `AssetLoaderEntity` / `PatchEntity` | YooAsset + `com.dories.yooassetsystem` |
| `GameEntry.ObjectPool` | `GameObjectPoolEntity` | `com.dories.objectpool` |
| `GameEntry.Audio` | `AudioEntity` | `com.dories.audio` |
| `GameEntry.Storage` | `StorageEntity` | `com.dories.storage` |
| `GameEntry.GameProfileInfo` | `IGameProfileInfo` | 内置 |

包不存在时属性不会编译出来（`#if DORIES_XXX_SUPPORT`）；预制体里删了对应节点则为 null。

## 启动与补丁

```csharp
public class GameLauncher : MonoBehaviour
{
    private void Start()
    {
        GameEntry.Patch
            .BuildNeedUpdateListener(downloader => downloader.StartDownload())
            .BuildPatchCompleteListener(() =>
            {
                GameEntry.Asset.SetDefaultPackage("DefaultPackage");
                // UISystem 勾了 Auto Init 时已初始化
                if (!GameEntry.UI.IsInit)
                    GameEntry.UI.Init();
                // 从这里开始进入游戏
            })
            .BuildPatchFailedListener(error => Debug.LogError($"Patch failed: {error}"))
            .BuildPatchErrorListener(error => Debug.LogError($"Patch error: {error}"))
            .StartPatch();
    }
}
```

- 监听器都要在 `StartPatch()` 之前设好；资源加载要等补丁完成、`SetDefaultPackage` 之后。
- 示例里各 `XxxTestNode.Start` 就是这个写法。

## UI

- 界面 = 预制体 + 挂一个 `UIPanelEntity` 子类。生命周期用 `protected override`：`OnCreate` / `OnOpen` / `OnPopupOpen` / `OnClose` / `OnRelease`（都带 `object userData`）。被别的界面盖住时要回调就实现 `IOnCovered`。
- 地址由 UISystem Inspector 上选的 `IPanelAddressResolver` 决定。`DoriesAddressablePathResolver` 默认地址 = 类名，继承它覆写 `PackageName` / `AssetPath`。
- 分组 `UIGroup`：`Main` < `Window` < `PopUp` < `Top`；同组内用 `layerPriority` 排序。

| 要做的事 | 调用 |
| --- | --- |
| 打开 | `OpenPanelAsync<T>(group, userData, onComplete, layerPriority)`；要 await 用 `OpenPanelAsync(typeof(T), group)`（Task）或 `OpenPanelAsyncUniTask` |
| 关闭 / 查询 | `ClosePanel<T>()`；`IsPanelOpen<T>()` |
| 释放 | `ReleasePanel<T>()`；`ReleasePanels(group)`；换场景时 `ReleaseAllPanels(typeof(LoadingPanel))` 只留指定界面 |
| 预加载 | `PreloadPanel<T>(onComplete)` / `PreloadPanelAsync<T>()` |
| 弹窗队列 | `AddPopUpPanel<T>(priority, group)` 若干个，然后 `StartPopupPanel()`；`RemovePopUpPanel<T>()` |

会抛 `InvalidOperationException` 的情况：UISystem 未 `Init` 就调用（`IsPanelOpen` 除外，返回 false）；关闭未打开的界面（先 `IsPanelOpen` 判断）；预加载已加载的界面；同一界面重复 `AddPopUpPanel`；重复 `StartPopupPanel`；弹窗队列里遇到已打开的界面。普通 `OpenPanelAsync` 重复打开不会抛，只打警告并返回同一个界面。

界面资源加载失败时不抛异常：打 Error 日志，打开回调和 `await` 拿到 null（先判空），之后可以重新打开；预加载失败也会回调完成；弹窗队列里某个界面加载失败会接着弹下一个。

关闭的界面在 Inspector 的 Auto Release 开启时，超过 Auto Release Time（默认 60 秒）自动释放。

## 其它系统常用调用

细节看对应包的 README。

- **Asset**：`SetDefaultPackage(name)`；`var assetRef = await LoadAssetAsync<T>(address)`，资源在 `assetRef.Asset`，用完 `assetRef.Dispose()`（加载失败返回 null，不用释放）；`LoadSceneAsync(...)`；`LoadRawFileTextAsync` / `LoadRawFileBytesAsync`。
- **ObjectPool**（key = 预制体地址）：`PrewarmAsync(key, count, keepAlive)`；`await SpawnAsync(key, position, rotation)`；`Despawn(go)`；`ReleasePool(key)` / `ReleaseUnused()`。
- **Audio**：`PlayMusicAsync(location, fade)` / `StopMusic()`；`int id = await PlaySoundAsync(location)`、`PlaySoundAtAsync(location, position)`、`StopSound(id)`；高频音效 `PreloadAsync(location, keepAlive: true)`；`SetVolume` / `SetMute(AudioChannel.Music 或 Sound)`。
- **Storage**：`Save(key, value, file)`、`Load(key, defaultValue, file)`、`TryLoad`、`HasKey`、`DeleteKey`、`Flush()`。

## 工程配置

- GameEntry Inspector：帧率、时间缩放、Game Profile（`IGameProfileInfo` 实现）、Log Sink（`ILogSink` 实现）。UISystem Inspector：Auto Init、Auto Release、资源提供者 / 地址解析器类型。
- 这些类型选择器从 `Assets/AssemblyScanConfig.asset` 列出的程序集里找实现；实现写在业务程序集里时要把程序集加进去。
- YooAsset 收集器配置（`BundleCollectorSetting`）全工程只能有一份，由工程自己建；示例用的规则在 `Sample~/BundleCollectorConfig.xml`。

## 修改 GameFramework 本身时

- 改 `.prefab` / `.unity` 走 Editor（`unity command`），不要手改 YAML。
- 示例在 `Sample~`，Unity 不导入。要在 Editor 里跑就临时拷进 `Assets`，提交前删掉拷贝；不要把 `Sample~` 改名后提交。
- 新系统做成独立的 `com.dories.*` 包：GameFramework 的 asmdef 用 versionDefines 定义 `DORIES_XXX_SUPPORT`，`GameEntry` 里用 `#if` 加静态属性，预制体加子节点。
- 改了公开 API：同步改本文件、`README.md`、`CHANGELOG.md`，并升 `package.json` 版本。
