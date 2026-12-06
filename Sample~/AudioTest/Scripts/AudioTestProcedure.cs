using Cysharp.Threading.Tasks;
using GameFramework.Runtime.Procedure;
using GameFramework.Runtime.GameBase;

namespace GameFramework.Test.AudioTest.Scripts
{
    /// <summary>
    /// 音效示例流程：补丁完成后进入，进入时预加载高频音效。
    /// </summary>
    public class AudioTestProcedure : ProcedureBase
    {
        public const string Click = "Click";

        public override void OnEnter()
        {
            base.OnEnter();

            // 高频音效预加载并常驻，避免首次播放的加载延迟
            GameEntry.Audio.PreloadAsync(Click, keepAlive: true).Forget();
        }
    }
}
