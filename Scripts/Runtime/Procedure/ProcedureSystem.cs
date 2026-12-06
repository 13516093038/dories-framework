using System;
using UnityHFSM;

namespace GameFramework.Runtime.Procedure
{
    /// <summary>
    /// 流程状态机：继承 UnityHFSM 状态机，以流程类型为状态 Id。
    /// AddProcedure 注册 → Start 进入入口流程 → 每帧 OnLogic → Dispose 退出。
    /// 条件转换、触发器、ExitTime 等直接使用 UnityHFSM 的 API。
    /// </summary>
    public sealed class ProcedureSystem : StateMachine<Type, Type, string>, IDisposable
    {
        /// <summary>
        /// 当前流程，未运行时为 null。
        /// </summary>
        public ProcedureBase CurrentProcedure => IsInitialized ? ActiveState as ProcedureBase : null;

        /// <summary>
        /// 以流程自身类型为 Id 注册流程。
        /// </summary>
        public ProcedureSystem AddProcedure(ProcedureBase procedure)
        {
            if (procedure == null)
                throw new ArgumentNullException(nameof(procedure));

            AddState(procedure.GetType(), procedure);
            return this;
        }

        /// <summary>
        /// 从指定流程启动。
        /// </summary>
        public void Start<T>() where T : ProcedureBase => Start(typeof(T));

        /// <summary>
        /// 从指定流程启动。
        /// </summary>
        public void Start(Type procedureType)
        {
            if (IsInitialized)
                throw new InvalidOperationException("Procedure is already running.");

            SetStartState(procedureType);
            Init();
        }

        /// <summary>
        /// 请求切换流程。当前流程 needsExitTime 时会等待其 StateCanExit，forceInstantly 可强制立刻切换。
        /// </summary>
        public void ChangeProcedure<T>(bool forceInstantly = false) where T : ProcedureBase
        {
            if (!IsInitialized)
                throw new InvalidOperationException("Procedure is not running, call Start first.");

            RequestStateChange(typeof(T), forceInstantly);
        }

        /// <summary>
        /// 退出当前流程。
        /// </summary>
        public void Dispose()
        {
            if (IsInitialized)
                OnExit();
        }
    }
}
