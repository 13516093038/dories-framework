using GameFramework.Runtime.Procedure;
using UnityEngine;

namespace GameFramework.Test.ProcedureTest.Scripts
{
    public sealed class ProcedureLoad : ProcedureBase
    {
        public override void OnEnter()
        {
            Debug.Log("ProcedureLoad：资源加载完成，进入游戏流程。");
            ChangeProcedure<ProcedureGame>();
        }
    }
}
