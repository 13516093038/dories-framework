using GameFramework.Runtime.Procedure;
using GameFramework.Runtime.GameBase;
using UnityEngine;

namespace GameFramework.Test.UITest.Scripts
{
    /// <summary>
    /// 示例入口流程：跑补丁，完成后设默认包、初始化 UI，进入 UITestProcedure。
    /// 补丁流程属于项目业务（下载确认、失败重试等按需处理），框架不内置。
    /// </summary>
    public class UITestPatchProcedure : ProcedureBase
    {
        public override void OnEnter()
        {
            base.OnEnter();

            GameEntry.Patch
                .BuildNeedUpdateListener(downloader => downloader.StartDownload())
                .BuildPatchCompleteListener(() =>
                {
                    GameEntry.Asset.SetDefaultPackage("DefaultPackage");
                    // UISystem 勾了 Auto Init 时已初始化
                    if (!GameEntry.UI.IsInit)
                        GameEntry.UI.Init();
                    ChangeProcedure<UITestProcedure>();
                })
                .BuildPatchFailedListener(error => Debug.LogError($"Patch failed: {error}"))
                .BuildPatchErrorListener(error => Debug.LogError($"Patch error: {error}"))
                .StartPatch();
        }
    }
}
