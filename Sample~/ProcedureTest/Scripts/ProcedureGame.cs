using GameFramework.Runtime.Procedure;
using UnityEngine;
using UnityHFSM;

namespace GameFramework.Test.ProcedureTest.Scripts
{
    /// <summary>
    /// 游戏流程：进入时创建 UnityHFSM 游戏状态机，按键转换由 TransitionOnKey 声明。
    /// </summary>
    public sealed class ProcedureGame : ProcedureBase
    {
        private enum GameState
        {
            Idle,
            Playing,
            Pause,
            Over
        }

        private StateMachine<GameState> _gameFsm;

        /// <summary>
        /// 当前游戏状态名称，供界面显示。
        /// </summary>
        public string CurrentGameStateName => _gameFsm is { IsInitialized: true } ? _gameFsm.ActiveStateName.ToString() : string.Empty;

        public override void OnEnter()
        {
            Debug.Log("ProcedureGame：进入游戏流程，创建游戏状态机。");
            _gameFsm = new StateMachine<GameState>();
            _gameFsm.AddState(GameState.Idle, onEnter: _ => Debug.Log("Idle：按 Space 开始。"));
            _gameFsm.AddState(GameState.Playing, onEnter: _ => Debug.Log("Playing：P 暂停，K 结束。"));
            _gameFsm.AddState(GameState.Pause, onEnter: _ => Debug.Log("Pause：按 Space 继续。"));
            _gameFsm.AddState(GameState.Over, onEnter: _ => Debug.Log("Over：按 R 重来。"));
            _gameFsm.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Idle, GameState.Playing, KeyCode.Space));
            _gameFsm.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Playing, GameState.Pause, KeyCode.P));
            _gameFsm.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Playing, GameState.Over, KeyCode.K));
            _gameFsm.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Pause, GameState.Playing, KeyCode.Space));
            _gameFsm.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Over, GameState.Idle, KeyCode.R));
            _gameFsm.SetStartState(GameState.Idle);
            _gameFsm.Init();
        }

        public override void OnLogic() => _gameFsm.OnLogic();

        public override void OnExit()
        {
            _gameFsm.OnExit();
            _gameFsm = null;
        }
    }
}
