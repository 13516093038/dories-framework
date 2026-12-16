# 新项目启动清单

## 第 1 天：骨架

- [ ] LTS 版本建项目，选渲染管线（多数用 URP）
- [ ] git + Unity `.gitignore` + Git LFS（`*.psd *.fbx *.wav *.png` 等）
- [ ] Project Settings → Editor：Asset Serialization **Force Text**，Version Control **Visible Meta Files**（初始化菜单会设置）
- [ ] 安装 Dories：全部从 OpenUPM 装（scopes 写 `com.dories`、`com.cysharp.unitask`、`com.tuyoogame.yooasset`、`com.inspiaaa.unityhfsm`，片段见 GameFramework README）——GameFramework + UniTask + `com.dories.yooassetsystem`（自动带 YooAsset）；按需 `com.dories.objectpool` / `audio` / `storage` / `event`；UnityHFSM `com.inspiaaa.unityhfsm`
- [ ] `npx skills add 13516093038/dories-framework` 装本 skill；项目根目录 CLAUDE.md 写项目特有约定（见文末）
- [ ] 菜单 **Dories → 初始化工程**：生成 `architecture.md` 的目录和 asmdef（Launcher（AOT）/ Config / Gameplay / UI / Bootstrap（热更）/ Editor / Tests）、Launch 场景、Launcher / GameMain 模板，设好 Force Text 与可见 meta，并把本 Skill 复制到 `.claude/skills/` 和 `.agents/skills/`
- [ ] 安装 Input System，Active Input Handling 设为 Input System Package
- [ ] 安装 HybridCLR，`HybridCLR/Installer`；Scripting Backend 设为 IL2CPP
- [ ] 建 YooAsset 收集器配置（全工程一份），`Res/` 下各目录加收集器
- [ ] 建 `Luban/` 工程，导出到 `Scripts/Config/Gen/` 和 `Res/Config/`

## 第 2–3 天：启动链路

- [ ] `Launch.unity`：GameEntry 预制体 + Launcher；Build Settings 只放它（初始化菜单已生成，这里补全 Launcher 的补丁与 DLL 加载）
- [ ] Launcher（AOT）：补丁 → `SetDefaultPackage` → 补充元数据 → 加载热更 DLL → 反射调用热更入口；编辑器快速启动开关
- [ ] 热更入口 `GameMain.Start`：`Cfg.Initialize`、建流程状态机（UnityHFSM）、驱动它的常驻 MonoBehaviour
- [ ] `Config/Extensions/Cfg.cs` 静态入口（写法见 `examples.md`）
- [ ] 打包脚本：`HybridCLR/Generate/All` → 编译热更 DLL → 复制 DLL 与补充元数据为 `Res/HotUpdateDlls/*.dll.bytes`
- [ ] **真机验证一次热更**：改一行热更代码的日志，只更新 DLL，确认生效
- [ ] EditMode 测试能跑通

## 第一周：第一个垂直切片

用最小玩法走通整条链路：

- [ ] 输入（Input Actions）→ 命令 → 玩家状态机 → 移动
- [ ] 一种敌人：`TbEnemy` 一行 + 预制体放 `Res/Prefabs/` + `GameEntry.ObjectPool` 按地址生成
- [ ] 敌人死亡 → 事件 → UI 计分（验证事件和依赖方向）
- [ ] 血条：事件驱动，回调里直接刷新
- [ ] 一个界面：`UIPanelEntity` 子类，打开 / 关闭 / 加载失败判空
- [ ] 一个 EditMode 单元测试（状态机或伤害计算这种纯 C# 逻辑）
- [ ] 一个技能：`TbAbility` 里用效果列表配出来，不写新类
- [ ] 真机 Profiler 记录基线（热更代码在解释器里跑，基线必须在真机上测）

## 之后按需引入

| 当出现…… | 引入 |
|---|---|
| 技能 / 道具超过 5 种 | Luban 多态效果 + 效果执行器（子类沙箱） |
| 需要撤销或回放 | 命令保存执行前状态 |
| 同屏单位上百且要邻近查询 | 均匀网格空间分区 |
| 上千个同类对象各自 `Update` | 统一的 Tick 管理者 |
| 游戏自己的服务多、依赖复杂 | VContainer 或项目自己的注册表 |
| 策划要写逻辑 | 先扩展 Luban 效果 / 条件 bean，再考虑可视化编辑器 |
| Profiler 证明遍历是瓶颈 | 先把算法移到 AOT（记录：不可热修），再 Jobs + Burst |

**不要提前引入**，第一次真正需要时再加。

## 项目 CLAUDE.md 里写什么

本 skill 管通用规则，项目根目录的 CLAUDE.md / AGENTS.md 只写本项目特有的：

- Unity、HybridCLR、YooAsset、Luban 的版本；YooAsset 包名、是否开启可寻址；Luban 代码风格与导出目录
- 项目程序集名（替换本 skill 里的 `Game.*`）和热更入口的完整类名
- 游戏自己的服务用什么方式获取（传参 / 自写注册表 / VContainer）
- 网络框架、命名例外、其它特殊规则
