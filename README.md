# Dories GameFramework

游戏入口、UI 面板调度与平台安全区适配。

## 安装

从 [OpenUPM](https://openupm.com/packages/com.dories.gameframework/) 安装。在 `Packages/manifest.json` 中加入（按需删掉不用的包）：

```json
"scopedRegistries": [
  {
    "name": "package.openupm.com",
    "url": "https://package.openupm.com",
    "scopes": ["com.dories", "com.cysharp.unitask", "com.tuyoogame.yooasset", "com.inspiaaa.unityhfsm"]
  }
],
"dependencies": {
  "com.dories.gameframework": "2.2.0",
  "com.cysharp.unitask": "2.5.11",
  "com.dories.yooassetsystem": "2.0.0",
  "com.dories.objectpool": "1.0.0",
  "com.dories.audio": "1.0.0",
  "com.dories.storage": "1.0.0",
  "com.dories.event": "2.0.0"
}
```

也可以用 [openupm-cli](https://openupm.com/docs/getting-started-cli.html)：`openupm add com.dories.gameframework com.cysharp.unitask com.dories.yooassetsystem`。

- `com.dories.logging` 作为依赖自动安装；`com.dories.yooassetsystem` 会自动带上 YooAsset 3.0.7。
- UniTask、YooAssetSystem、对象池、音频、存档、事件都是可选的，装上后 GameFramework 通过 versionDefines 自动启用对应功能。UI 的异步接口需要 UniTask。

`Prefabs/GameEntry.prefab` 只带 UI 节点。对象池、音频、存档是可选包（`com.dories.objectpool`、`com.dories.audio`、`com.dories.storage`）：装上后，选中场景里的 GameEntry（或打开预制体编辑），在 Inspector 里点「添加 ObjectPool / Audio / Storage」生成对应子节点。

## 初始化工程

新工程装好包后，点菜单 **Dories → 初始化工程**，按 AI Skill 里的目录约定一键生成：

- `Assets/_Project/` 下的目录（Scripts / Res / Art / Scenes / Settings）和 asmdef：`Game.Launcher`（AOT）、`Game.Config` / `Gameplay` / `UI` / `Bootstrap`（热更）、`Game.Editor`、`Game.Tests.EditMode`；只引用工程里已安装的框架和第三方程序集
- `Scenes/Launch.unity`：GameEntry 预制体 + Launcher，放在 Build Settings 第一位（其它场景取消勾选）
- `Launcher`（AOT）和 `GameMain`（热更入口）模板：直接 Play 即可走通 Launcher → 反射调用 `GameMain.Run`
- 序列化设为 Force Text，meta 文件可见
- 把包里的 AI Skill 复制到工程根目录的 `.claude/skills/` 和 `.agents/skills/`（每次覆盖成包里的版本；目标是软链接时跳过）

已存在的文件会跳过（Skill 除外），可以重复执行；升级框架后再点一次即可同步 Skill。HybridCLR、YooAsset 收集器、Luban 由项目自己接，清单见 Skill 的 `references/new-project.md`。

## AI Skill

仓库自带给 AI agent 用的 Skill（`.agents/skills/dories-gameframework/`）：框架用法，加上团队的开发方法论（架构、代码规范、HybridCLR 与 Luban、老项目改造、示例）。执行「初始化工程」会自动复制到工程里；也可以在使用方工程根目录执行：

```bash
npx skills add 13516093038/dories-framework
```

改了公开 API 时要同步更新这个 Skill。

## 程序集

- `GameFramework.Runtime`：`Scripts/Runtime`
- `GameFramework.Editor`：`Scripts/Editor`，仅编辑器

`DORIES_UNITASK_SUPPORT` 与 `DORIES_YOOASSET_SUPPORT` 会在对应包存在时由程序集自动定义。抖音安全区代码包在 `UNITY_WEBGL && DOUYINMINIGAME` 内。

## 工程配置

包内不带任何配置资产，以下配置都放在使用方工程的 `Assets` 下：

- **AssemblyScanConfig**：GameEntry Inspector 从这些程序集里查找 `IGameProfileInfo` / `ILogSink` 实现。首次需要时自动创建 `Assets/AssemblyScanConfig.asset`（默认扫描 `Assembly-CSharp` 和 `GameFramework.Runtime`），实现放在业务程序集里时把它加进去。
- **YooAsset 收集器配置**（`BundleCollectorSetting`）：工程内只能有一份，由工程自己建。

## Sample

Package Manager 中导入 **UI Test**。示例在 `Sample~`，未导入时不参与工程编译。示例用到的收集器配置在 `BundleCollectorConfig.xml`，导入后在 YooAsset 收集器窗口里导入该 xml。

## 内容

- **GameEntry**：跨场景常驻（重复的会被销毁），应用帧率与时间缩放，创建 `IGameProfileInfo`，并静态暴露各系统：`GameEntry.UI / Asset / Patch / ObjectPool / Audio / Storage`（对应包存在时才有）。
- **游戏流程**：框架不内置流程系统，由项目自己管理。各系统在 GameEntry 及其子节点的 `Awake` 中就绪，Unity 保证同次加载中所有 `Awake` 先于任何 `Start`，所以在场景里挂一个自己的脚本，在 `Start` 里开始即可；之后用 UniTask、状态机（如 UnityHFSM，参考示例 `ProcedureTest`）还是别的方式推进，由项目决定。补丁、登录等业务也由项目自己写，可参考示例里各 `XxxTestNode` 的 `StartAsync`（`GameEntry.Patch.StartPatchAsync` 需要 `com.dories.yooassetsystem` 2.1.0+）：

```csharp
public class GameLauncher : MonoBehaviour
{
    private void Start()
    {
        StartAsync().Forget();
    }

    private async UniTaskVoid StartAsync()
    {
        try
        {
            await GameEntry.Patch.StartPatchAsync(destroyCancellationToken);
        }
        catch (PatchFailedException e)
        {
            Debug.LogError($"Patch failed: {e.Message}");
            return;
        }

        GameEntry.Asset.SetDefaultPackage("DefaultPackage");
        GameEntry.Audio.PlayMusicAsync("MenuBgm").Forget();
        GameEntry.UI.OpenPanelAsync<MenuPanel>(UIGroup.Main);
    }
}
```
- **ObjectPool**：`GameEntry` 预制体下的 `GameObjectPoolEntity`，自动用同场景的 `AssetLoaderEntity` 加载预制体，Inspector 在 Play Mode 显示各池状态。
- **Audio**：`GameEntry` 预制体下的 `AudioEntity`，背景音乐淡入淡出、音效复用、分通道音量，AudioClip 经 `AssetLoaderEntity` 加载。
- **UISystem / PanelScheduler**：按层级打开、关闭、预加载和弹出面板。
- **SafeArea**：按平台读取安全区。通用实现走 `Screen.safeArea`，抖音小游戏走 `TT.GetSystemInfo()`。
