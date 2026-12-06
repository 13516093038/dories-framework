using GameFramework.Runtime.Procedure;
using UnityEngine;

namespace GameFramework.Test.ProcedureTest.Scripts
{
    /// <summary>
    /// 流程示例引导：Launch -> Load -> Game，并在 Game 内驱动游戏状态机输入。
    /// </summary>
    [AddComponentMenu("Dories/GameFramework/Procedure Sample")]
    public sealed class ProcedureSampleBootstrap : MonoBehaviour
    {
        private ProcedureSystem _procedureSystem;

        private void Awake()
        {
            _procedureSystem = new ProcedureSystem();
            _procedureSystem
                .AddProcedure(new ProcedureLaunch())
                .AddProcedure(new ProcedureLoad())
                .AddProcedure(new ProcedureGame());
            _procedureSystem.Start<ProcedureLaunch>();
        }

        private void Update()
        {
            _procedureSystem.OnLogic();
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16f, 16f, 420f, 160f), GUI.skin.box);
            GUILayout.Label("GameFramework Procedure Sample");
            GUILayout.Label($"流程：{_procedureSystem?.CurrentProcedure?.GetType().Name}");
            if (_procedureSystem?.CurrentProcedure is ProcedureGame procedureGame)
            {
                GUILayout.Label($"游戏状态：{procedureGame.CurrentGameStateName}");
            }

            GUILayout.Label("Space 开始/继续   P 暂停   K 结束   R 重来");
            GUILayout.EndArea();
        }

        private void OnDestroy()
        {
            _procedureSystem?.Dispose();
            _procedureSystem = null;
        }
    }
}
