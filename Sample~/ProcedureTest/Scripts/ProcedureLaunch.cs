using GameFramework.Runtime.Procedure;
using UnityEngine;

namespace GameFramework.Test.ProcedureTest.Scripts
{
    public sealed class ProcedureLaunch : ProcedureBase
    {
        public override void OnEnter()
        {
            Debug.Log("ProcedureLaunch：启动完成，进入加载流程。");
            ChangeProcedure<ProcedureLoad>();
        }
    }
}
