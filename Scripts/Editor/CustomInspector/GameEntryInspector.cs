using Dories.Logging;
using GameFramework.Editor.Misc;
using GameFramework.Runtime.GameBase.GameProfile;
using UnityEditor;
using UnityEngine;

namespace GameFramework.Editor.CustomInspector
{
    [CustomEditor(typeof(GameFramework.Runtime.GameBase.GameEntry))]
    public class GameEntryInspector : UnityEditor.Editor
    {
        private SerializedProperty _targetFrameRateProperty;
        private SerializedProperty _timeScaleProperty;
        private SerializedProperty _gameProfileInfoProperty;
        private SerializedProperty _logSinkProperty;

        private void OnEnable()
        {
            _gameProfileInfoProperty = serializedObject.FindProperty("_gameProfileInfo");
            _logSinkProperty = serializedObject.FindProperty("_logSink");
            _targetFrameRateProperty = serializedObject.FindProperty("_targetFrameRate");
            _timeScaleProperty = serializedObject.FindProperty("_timeScale");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(_targetFrameRateProperty);
            EditorGUILayout.PropertyField(_timeScaleProperty);
            DrawGameProfiles();
            DrawLogSink();
            serializedObject.ApplyModifiedProperties();
            DrawOptionalSystems();
        }

        /// <summary>
        /// 已安装但 GameEntry 下还没有节点的可选系统，各给一个按钮新建子节点并挂上组件。
        /// </summary>
        private void DrawOptionalSystems()
        {
#if DORIES_OBJECTPOOL_SUPPORT
            DrawAddSystem<Dories.ObjectPool.Runtime.GameObjectPoolEntity>("ObjectPool");
#endif
#if DORIES_AUDIO_SUPPORT
            DrawAddSystem<Dories.Audio.Runtime.AudioEntity>("Audio");
#endif
#if DORIES_STORAGE_SUPPORT
            DrawAddSystem<Dories.Storage.Runtime.StorageEntity>("Storage");
#endif
        }

        private void DrawAddSystem<T>(string nodeName) where T : Component
        {
            var entry = (Component)target;
            if (entry.GetComponentInChildren<T>(true) != null)
                return;

            // 预制体资源不能直接加子节点，要打开预制体或在场景实例上加
            using (new EditorGUI.DisabledScope(PrefabUtility.IsPartOfPrefabAsset(entry)))
            {
                if (!GUILayout.Button($"添加 {nodeName}"))
                    return;
            }

            var node = new GameObject(nodeName);
            Undo.RegisterCreatedObjectUndo(node, $"Add {nodeName}");
            Undo.SetTransformParent(node.transform, entry.transform, $"Add {nodeName}");
            Undo.AddComponent<T>(node);
        }

        private void DrawGameProfiles()
        {
            InspectorTypeSelector.DrawTypeSelector("Game Profile", serializedObject, _gameProfileInfoProperty, typeof(IGameProfileInfo));
        }

        private void DrawLogSink()
        {
            // Log Sink 可选：没有自定义实现时不画，避免选择器报错
            if (InspectorTypeSelector.GetTypesByScanConfig(typeof(ILogSink)).Count > 0)
                InspectorTypeSelector.DrawTypeSelector("Log Sink", serializedObject, _logSinkProperty, typeof(ILogSink));
        }
    }
}
