using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameFramework.Editor.Init
{
    /// <summary>
    /// Dories/初始化工程：按 dories-gameframework Skill 的目录约定建目录、asmdef、Launch 场景和 Launcher / GameMain 模板。
    /// 已存在的文件和场景一律跳过（Skill 除外，每次覆盖），可以重复执行；HybridCLR、Luban、YooAsset 收集器由项目自己配置。
    /// </summary>
    public static class ProjectInitializer
    {
        private const string Root = "Assets/_Project";
        private const string Scripts = Root + "/Scripts";
        private const string ScenePath = Root + "/Scenes/Launch.unity";
        private const string GameEntryPrefabGuid = "2a4be354c750846ce897ecb4a53304f5";
        private const string LauncherTypeName = "Game.Launcher.Launcher, Game.Launcher";
        private const string PendingKey = "Dories.ProjectInitializer.PendingLauncher";
        private const string SkillName = "dories-gameframework";

        private static readonly string[] Folders =
        {
            Scripts + "/Launcher", Scripts + "/Config/Gen", Scripts + "/Config/Extensions", Scripts + "/Gameplay",
            Scripts + "/UI", Scripts + "/Bootstrap", Scripts + "/Editor",
            Root + "/Res/Config", Root + "/Res/HotUpdateDlls", Root + "/Res/Prefabs", Root + "/Res/UI",
            Root + "/Res/Audio", Root + "/Res/Scenes",
            Root + "/Art", Root + "/Scenes", Root + "/Settings",
            "Assets/Tests/EditMode",
        };

        // 热更程序集按需引用的框架与第三方程序集，只引用工程里实际存在的
        private static readonly string[] Framework =
        {
            "GameFramework.Runtime", "Dories.Logging.Runtime", "Dories.YooAssetSystem.Runtime", "Dories.ObjectPool.Runtime",
            "Dories.Audio.Runtime", "Dories.Storage.Runtime", "Dories.Event.Runtime", "UniTask", "YooAsset",
        };

        [MenuItem("Dories/初始化工程")]
        private static void Menu()
        {
            const string message =
                "将在 Assets/_Project 下创建目录、asmdef（Game.Launcher / Config / Gameplay / UI / Bootstrap / Editor / Tests.EditMode）、" +
                "Launch 场景（GameEntry + Launcher）和 Launcher / GameMain 模板；\n" +
                "Build Settings 里 Launch 放第一位，其它场景取消勾选；序列化设为 Force Text，meta 文件可见；\n" +
                "把 dories-gameframework Skill 复制到工程根目录的 .claude/skills 和 .agents/skills。\n\n" +
                "已存在的文件会跳过；Skill 每次覆盖为包里的版本。";
            if (!EditorUtility.DisplayDialog("初始化工程", message, "初始化", "取消"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Initialize();

            EditorUtility.DisplayDialog("初始化工程",
                "完成。编译结束后 Launch 场景会自动挂上 Launcher，直接 Play 即可看到 GameMain 的日志。\n\n" +
                "还需要项目自己做：安装 HybridCLR 并登记热更程序集（Config → Gameplay → UI → Bootstrap）、" +
                "建 YooAsset 收集器、接 Luban。清单见 Skill 的 references/new-project.md。", "好");
        }

        /// <summary>
        /// 不弹窗的初始化，供菜单和测试调用。
        /// </summary>
        internal static void Initialize()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            foreach (var folder in Folders)
                Directory.CreateDirectory(folder);

            WriteAssemblies();
            WriteFile(Scripts + "/Launcher/Launcher.cs", LauncherTemplate);
            WriteFile(Scripts + "/Bootstrap/GameMain.cs", GameMainTemplate);
            AssetDatabase.Refresh();

            CreateLaunchScene();
            PutSceneFirstInBuild();
            CopySkill();

            // 新脚本要等编译完才能挂到场景上；已经编译过（重复执行）就立即挂
            SessionState.SetBool(PendingKey, true);
            AttachLauncher();
        }

        private static void WriteAssemblies()
        {
            var existing = new HashSet<string>(CompilationPipeline.GetAssemblies().Select(a => a.name));
            string[] Pick(params string[] names) => names.Where(n => n.StartsWith("Game.") || existing.Contains(n)).ToArray();

            WriteAsmdef(Scripts + "/Launcher", "Game.Launcher",
                Pick("GameFramework.Runtime", "Dories.Logging.Runtime", "Dories.YooAssetSystem.Runtime", "YooAsset", "UniTask", "HybridCLR.Runtime"));
            WriteAsmdef(Scripts + "/Config", "Game.Config", Pick("Luban.Runtime"));
            WriteAsmdef(Scripts + "/Gameplay", "Game.Gameplay", Pick(Framework.Prepend("Game.Config").ToArray()));
            WriteAsmdef(Scripts + "/UI", "Game.UI",
                Pick(Framework.Concat(new[] { "Game.Gameplay", "Game.Config", "Unity.TextMeshPro" }).ToArray()));
            WriteAsmdef(Scripts + "/Bootstrap", "Game.Bootstrap",
                Pick(Framework.Concat(new[] { "Game.UI", "Game.Gameplay", "Game.Config", "UnityHFSM" }).ToArray()));
            WriteAsmdef(Scripts + "/Editor", "Game.Editor", Array.Empty<string>(), editorOnly: true);
            WriteAsmdef("Assets/Tests/EditMode", "Game.Tests.EditMode",
                new[] { "Game.Gameplay", "Game.Config", "UnityEngine.TestRunner", "UnityEditor.TestRunner" }, editorOnly: true, tests: true);
        }

        private static void WriteAsmdef(string folder, string name, string[] references, bool editorOnly = false, bool tests = false)
        {
            var asmdef = new AsmdefData
            {
                name = name,
                rootNamespace = name.Replace(".Tests.EditMode", ".Tests"),
                references = references,
                includePlatforms = editorOnly ? new[] { "Editor" } : Array.Empty<string>(),
                overrideReferences = tests,
                precompiledReferences = tests ? new[] { "nunit.framework.dll" } : Array.Empty<string>(),
                autoReferenced = !tests,
                defineConstraints = tests ? new[] { "UNITY_INCLUDE_TESTS" } : Array.Empty<string>(),
            };
            WriteFile($"{folder}/{name}.asmdef", JsonUtility.ToJson(asmdef, true));
        }

        private static void WriteFile(string path, string content)
        {
            if (!File.Exists(path))
                File.WriteAllText(path, content);
        }

        /// <summary>
        /// 把包里的 dories-gameframework Skill 复制到工程根目录的 .claude/skills 和 .agents/skills，每次覆盖成包里的版本。
        /// 目标是软链接时跳过，不动项目自己的链接方式。
        /// </summary>
        private static void CopySkill()
        {
            // Path.GetFullPath 能把 Packages/ 下的虚拟路径解析成 PackageCache 里的实际路径
            string prefabPath = AssetDatabase.GUIDToAssetPath(GameEntryPrefabGuid);
            if (string.IsNullOrEmpty(prefabPath))
                return;
            string packageRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(prefabPath)));
            string source = Path.Combine(packageRoot, ".agents", "skills", SkillName);
            if (!Directory.Exists(source))
            {
                Debug.LogWarning($"[ProjectInitializer] 包里没有 Skill：{source}");
                return;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            foreach (var dir in new[] { ".claude", ".agents" })
            {
                string target = Path.Combine(projectRoot, dir, "skills", SkillName);
                if (Directory.Exists(target))
                {
                    if (new DirectoryInfo(target).Attributes.HasFlag(FileAttributes.ReparsePoint))
                        continue;
                    Directory.Delete(target, true);
                }
                CopyDirectory(source, target);
            }
        }

        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            foreach (var dir in Directory.GetDirectories(source))
                CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
        }

        private static void CreateLaunchScene()
        {
            if (File.Exists(ScenePath))
                return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(GameEntryPrefabGuid));
            if (prefab == null)
            {
                Debug.LogError("[ProjectInitializer] 找不到 GameEntry 预制体");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            // UI 画布是 Screen Space - Camera，和示例场景一样指向场景主相机
            var canvas = entry.GetComponentInChildren<Canvas>(true);
            if (canvas != null)
                canvas.worldCamera = Camera.main;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void PutSceneFirstInBuild()
        {
            var others = EditorBuildSettings.scenes
                .Where(s => s.path != ScenePath)
                .Select(s => new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = others.Prepend(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }

        [DidReloadScripts]
        private static void OnScriptsReloaded()
        {
            if (SessionState.GetBool(PendingKey, false))
                EditorApplication.delayCall += AttachLauncher;
        }

        private static void AttachLauncher()
        {
            var type = Type.GetType(LauncherTypeName);
            if (type == null || !File.Exists(ScenePath))
                return; // 还没编译出来，等下一次脚本重载
            SessionState.EraseBool(PendingKey);

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            if (UnityEngine.Object.FindObjectOfType(type) != null)
                return;
            new GameObject("Launcher", type);
            EditorSceneManager.SaveScene(scene);
        }

        [Serializable]
        private class AsmdefData
        {
            public string name;
            public string rootNamespace;
            public string[] references;
            public string[] includePlatforms;
            public string[] excludePlatforms = Array.Empty<string>();
            public bool allowUnsafeCode;
            public bool overrideReferences;
            public string[] precompiledReferences;
            public bool autoReferenced;
            public string[] defineConstraints;
            public bool noEngineReferences;
        }

        private const string LauncherTemplate = @"using System;
using System.Linq;
using Dories.Logging;
using UnityEngine;

namespace Game.Launcher
{
    /// <summary>
    /// 启动场景脚本（AOT）：补丁 → 补充元数据 → 加载热更 DLL → 反射调用热更入口。
    /// 改了只能重新出包，保持最小；完整写法见 dories-gameframework Skill 的 references/examples.md。
    /// </summary>
    public sealed class Launcher : MonoBehaviour
    {
        private void Start()
        {
            // TODO: 接入 HybridCLR 和 YooAsset 后，在这里改为 StartAsync().Forget()：
            // GameEntry.Patch 补丁 → GameEntry.Asset.SetDefaultPackage → 补充元数据 → 按依赖顺序加载热更 DLL
            EnterHotUpdate();
        }

        private void EnterHotUpdate()
        {
            // 编辑器里（以及接入 HybridCLR 之前）热更程序集已由 Unity 加载，按名字找即可
            var entry = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == ""Game.Bootstrap"");
            if (entry == null)
            {
                Log.Error(""Launcher"", ""找不到 Game.Bootstrap 程序集"");
                return;
            }

            entry.GetType(""Game.Bootstrap.GameMain"").GetMethod(""Run"").Invoke(null, null);
        }
    }
}
";

        private const string GameMainTemplate = @"using Dories.Logging;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// 热更入口：由 Launcher 反射调用 Run。
    /// </summary>
    public sealed class GameMain : MonoBehaviour
    {
        /// <summary>
        /// 热更世界的唯一入口。改名或改签名要同步改 Launcher。
        /// </summary>
        public static void Run()
        {
            var go = new GameObject(nameof(GameMain));
            DontDestroyOnLoad(go);
            go.AddComponent<GameMain>();
        }

        private void Start()
        {
            Log.Info(""GameMain"", ""进入热更入口"");
            // TODO: Cfg.Initialize（Luban）、建流程状态机（UnityHFSM）并在 Update 里 OnLogic，写法见 Skill 的 references/examples.md
        }
    }
}
";
    }
}
