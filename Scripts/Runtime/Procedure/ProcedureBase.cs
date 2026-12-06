using System;
using UnityHFSM;

namespace GameFramework.Runtime.Procedure
{
    /// <summary>
    /// 流程基类：UnityHFSM 的类状态。重写 OnEnter / OnLogic / OnExit，用 ChangeProcedure 切换流程。
    /// </summary>
    public abstract class ProcedureBase : ActionState<Type, string>
    {
        protected ProcedureBase(bool needsExitTime = false, bool isGhostState = false)
            : base(needsExitTime, isGhostState)
        {
        }

        /// <summary>
        /// 所在的流程状态机，未注册时为 null。
        /// </summary>
        public ProcedureSystem Procedure => fsm as ProcedureSystem;

        /// <summary>
        /// 请求切换到指定流程。
        /// </summary>
        protected void ChangeProcedure<T>(bool forceInstantly = false) where T : ProcedureBase
        {
            ProcedureSystem procedure = Procedure
                ?? throw new InvalidOperationException($"Procedure '{GetType().Name}' is not added to a ProcedureSystem.");
            procedure.ChangeProcedure<T>(forceInstantly);
        }
    }
}
