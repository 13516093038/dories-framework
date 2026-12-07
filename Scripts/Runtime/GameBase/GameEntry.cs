using Dories.Logging;
using GameFramework.Runtime.GameBase.GameProfile;
using GameFramework.Runtime.UI;
using GameFramework.Runtime.Utils;
using UnityEngine;
#if DORIES_YOOASSET_SUPPORT
using Dories.YooassetSystem.Runtime.AssetLoader;
using Dories.YooAssetSystem.Runtime.Patch;
#endif
#if DORIES_OBJECTPOOL_SUPPORT
using Dories.ObjectPool.Runtime;
#endif
#if DORIES_AUDIO_SUPPORT
using Dories.Audio.Runtime;
#endif
#if DORIES_STORAGE_SUPPORT
using Dories.Storage.Runtime;
#endif

namespace GameFramework.Runtime.GameBase
{
    /// <summary>
    /// 游戏入口：跨场景常驻，静态暴露各系统。
    /// 各系统挂在 GameEntry 的子节点上，Awake 时取到；游戏流程由项目自己的脚本在 Start 里开始（此时所有 Awake 已执行）。
    /// </summary>
    public class GameEntry : MonoBehaviour
    {
        [SerializeField, Range(30, 120)] private float _targetFrameRate = 60f;
        [SerializeField, Range(0f, 10f)] private float _timeScale = 1f;

        [SerializeField] private string _gameProfileInfo;
        [SerializeField] private string _logSink;

        public static IGameProfileInfo GameProfileInfo { get; private set; }
        public static UISystem UI { get; private set; }
#if DORIES_YOOASSET_SUPPORT
        public static AssetLoaderEntity Asset { get; private set; }
        public static PatchEntity Patch { get; private set; }
#endif
#if DORIES_OBJECTPOOL_SUPPORT
        public static GameObjectPoolEntity ObjectPool { get; private set; }
#endif
#if DORIES_AUDIO_SUPPORT
        public static AudioEntity Audio { get; private set; }
#endif
#if DORIES_STORAGE_SUPPORT
        public static StorageEntity Storage { get; private set; }
#endif

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            ApplyTimeSettings();

            // 留空则沿用 Log.Sink 当前值（默认 UnityLogSink，或已在代码里设置的实现）
            if (!string.IsNullOrEmpty(_logSink))
                Log.Sink = TypeUtil.CreateTypeInstance<ILogSink>(_logSink);

            GameProfileInfo = TypeUtil.CreateTypeInstance<IGameProfileInfo>(_gameProfileInfo);

            UI = GetComponentInChildren<UISystem>(true);
#if DORIES_YOOASSET_SUPPORT
            Asset = GetComponentInChildren<AssetLoaderEntity>(true);
            Patch = GetComponentInChildren<PatchEntity>(true);
#endif
#if DORIES_OBJECTPOOL_SUPPORT
            ObjectPool = GetComponentInChildren<GameObjectPoolEntity>(true);
#endif
#if DORIES_AUDIO_SUPPORT
            Audio = GetComponentInChildren<AudioEntity>(true);
#endif
#if DORIES_STORAGE_SUPPORT
            Storage = GetComponentInChildren<StorageEntity>(true);
#endif

            Log.Info("GameEntry", $"GameProfileInfo: {GameProfileInfo.GameVersion}");
        }

        private void OnDestroy()
        {
            UI = null;
#if DORIES_YOOASSET_SUPPORT
            Asset = null;
            Patch = null;
#endif
#if DORIES_OBJECTPOOL_SUPPORT
            ObjectPool = null;
#endif
#if DORIES_AUDIO_SUPPORT
            Audio = null;
#endif
#if DORIES_STORAGE_SUPPORT
            Storage = null;
#endif
        }

        // Play Mode 下在 Inspector 调整时即时生效
        private void OnValidate()
        {
            if (Application.isPlaying)
                ApplyTimeSettings();
        }

        private void ApplyTimeSettings()
        {
            Application.targetFrameRate = Mathf.RoundToInt(_targetFrameRate);
            Time.timeScale = _timeScale;
        }
    }
}
