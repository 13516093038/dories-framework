using Cysharp.Threading.Tasks;
using Dories.ObjectPool.Runtime;
using GameFramework.Runtime.GameBase;
using UnityEngine;

namespace GameFramework.Test.ObjectPoolTest.Scripts
{
    /// <summary>
    /// 对象池示例：Start 时跑补丁，完成后预热子弹池再显示按钮。
    /// </summary>
    public class ObjectPoolTestNode : MonoBehaviour
    {
        private GUIStyle _buttonStyle;
        private GUIStyle _labelStyle;

        // 收集规则 AddressByFileName，地址即预制体文件名
        private const string BulletKey = "PoolBullet";
        private bool _ready;

        private void Start()
        {
            // 补丁属于项目业务（下载确认、失败重试等按需处理），框架不内置
            GameEntry.Patch
                .BuildNeedUpdateListener(downloader => downloader.StartDownload())
                .BuildPatchCompleteListener(() =>
                {
                    GameEntry.Asset.SetDefaultPackage("DefaultPackage");
                    // 预热 20 个，keepAlive 后不参与空闲释放
                    GameEntry.ObjectPool.PrewarmAsync(BulletKey, 20, keepAlive: true).Forget();
                    _ready = true;
                })
                .BuildPatchFailedListener(error => Debug.LogError($"Patch failed: {error}"))
                .BuildPatchErrorListener(error => Debug.LogError($"Patch error: {error}"))
                .StartPatch();
        }

        private async UniTaskVoid Fire(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var go = await GameEntry.ObjectPool.SpawnAsync(BulletKey, Vector3.zero, Random.rotation);
                if (go != null)
                    go.GetComponent<PoolBullet>().Pool = GameEntry.ObjectPool;
            }
        }

        private void OnGUI()
        {
            if (!_ready) return;

            if (_buttonStyle == null)
            {
                _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 24 };
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 24 };
            }

            if (GUI.Button(new Rect(10, 10, 200, 80), "Fire x10", _buttonStyle))
            {
                Fire(10).Forget();
            }

            if (GUI.Button(new Rect(10, 100, 200, 80), "Fire x100", _buttonStyle))
            {
                Fire(100).Forget();
            }

            if (GUI.Button(new Rect(10, 190, 200, 80), "Release Unused", _buttonStyle))
            {
                GameEntry.ObjectPool.ReleaseUnused();
            }

            if (GUI.Button(new Rect(10, 280, 200, 80), "Release Pool", _buttonStyle))
            {
                GameEntry.ObjectPool.ReleasePool(BulletKey);
            }

            GUI.Label(new Rect(230, 10, 400, 80),
                $"Active: {GameEntry.ObjectPool.CountActive(BulletKey)}  Inactive: {GameEntry.ObjectPool.CountInactive(BulletKey)}",
                _labelStyle);
        }
    }
}
