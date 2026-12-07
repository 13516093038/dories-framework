using Dories.Logging;
using GameFramework.Editor.Misc;
using GameFramework.Runtime.GameBase.GameProfile;
using UnityEditor;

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
