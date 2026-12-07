using UnityEngine;
using UnityHFSM;

namespace GameFramework.Test.ProcedureTest.Scripts
{
    /// <summary>
    /// 用 UnityHFSM 自己管理游戏流程的参考写法：Launch → Load → Game，Game 是嵌套的子状态机。
    /// 框架不内置流程系统；项目在自己的脚本里建状态机，在 Update 中驱动即可。
    /// </summary>
    [AddComponentMenu("Dories/GameFramework/Game Flow Sample")]
    public sealed class GameFlowSample : MonoBehaviour
    {
        private enum Flow
        {
            Launch,
            Load,
            Game
        }

        private enum GameState
        {
            Idle,
            Playing,
            Pause,
            Over
        }

        private StateMachine<Flow> _flow;
        private StateMachine<Flow, GameState, string> _game;

        private void Start()
        {
            // 子状态机作为 Flow.Game 状态，进入 Game 时从 Idle 开始，离开时一并退出
            _game = new StateMachine<Flow, GameState, string>();
            _game.AddState(GameState.Idle, onEnter: _ => Debug.Log("Idle：按 Space 开始。"));
            _game.AddState(GameState.Playing, onEnter: _ => Debug.Log("Playing：P 暂停，K 结束。"));
            _game.AddState(GameState.Pause, onEnter: _ => Debug.Log("Pause：按 Space 继续。"));
            _game.AddState(GameState.Over, onEnter: _ => Debug.Log("Over：按 R 重来。"));
            _game.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Idle, GameState.Playing, KeyCode.Space));
            _game.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Playing, GameState.Pause, KeyCode.P));
            _game.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Playing, GameState.Over, KeyCode.K));
            _game.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Pause, GameState.Playing, KeyCode.Space));
            _game.AddTransition(new TransitionOnKey.Pressed<GameState>(GameState.Over, GameState.Idle, KeyCode.R));
            _game.SetStartState(GameState.Idle);

            _flow = new StateMachine<Flow>();
            _flow.AddState(Flow.Launch, onEnter: _ => Debug.Log("Launch：启动完成。"));
            // 实际项目里 Load 可以跑补丁、加载配置，完成后再转换；这里停留 1 秒模拟
            _flow.AddState(Flow.Load, onEnter: _ => Debug.Log("Load：加载中……"));
            _flow.AddState(Flow.Game, _game);
            _flow.AddTransition(Flow.Launch, Flow.Load);
            _flow.AddTransition(new TransitionAfter<Flow>(Flow.Load, Flow.Game, 1f));
            _flow.SetStartState(Flow.Launch);
            _flow.Init();
        }

        private void Update() => _flow.OnLogic();

        private void OnDestroy() => _flow?.OnExit();

        // 根状态机自身的 name 是 default(Flow)，GetActiveHierarchyPath 会多出一段，这里自己拼
        private string CurrentPath()
        {
            if (_flow is not { IsInitialized: true })
                return string.Empty;

            return _flow.ActiveStateName == Flow.Game ? $"Game/{_game.ActiveStateName}" : _flow.ActiveStateName.ToString();
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16f, 16f, 420f, 120f), GUI.skin.box);
            GUILayout.Label("Game Flow Sample（UnityHFSM）");
            GUILayout.Label($"当前：{CurrentPath()}");
            GUILayout.Label("Space 开始/继续   P 暂停   K 结束   R 重来");
            GUILayout.EndArea();
        }
    }
}
