using System;
using System.Collections.Generic;
using System.Reflection;
using GameFramework.Editor.Configs;
using UnityEditor;

namespace GameFramework.Editor.Misc
{
    public static class InspectorTypeSelector
    {
        public static void DrawTypeSelector(string title,SerializedObject serializedObject, SerializedProperty property, Type type)
        {
            List<Type> types = GetTypesByScanConfig(type);
            if (types.Count == 0)
            {
                EditorGUILayout.HelpBox("未找到 " + type.Name + " 的实现类。", MessageType.Error);
                property.stringValue = null;
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.Popup(title, 0, new string[] { "Null" });
                EditorGUI.EndChangeCheck();
                return;
            }
            bool found = false;
            int currentIndex = 0;
            string[] options = new string[types.Count];
            for (int i = 0; i < types.Count; i++)
            {
                options[i] = types[i].Name;
                if (types[i].FullName == property.stringValue)
                {
                    currentIndex = i;
                    found = true;
                }
            }

            if (!found)
            {
                EditorGUILayout.HelpBox("请选择 " + type.Name + " 的实现类。", MessageType.Warning);
                currentIndex = -1;
                property.stringValue = null;
            }
            EditorGUI.BeginChangeCheck();
            int nextIndex = EditorGUILayout.Popup(title, currentIndex, options);
            if (EditorGUI.EndChangeCheck())
            {
                property.stringValue = types[nextIndex].FullName;
            }
            serializedObject.ApplyModifiedProperties();
        }

        public static List<Type> GetTypesByScanConfig(Type type)
        {
            var assemblyNames = new HashSet<string>(AssemblyScanConfig.GetConfig().AssemblyNames);
            List<Type> gameProfiles = new List<Type>();

            // 只扫已加载的程序集：配置里的程序集不存在时（例如工程里没有 Assets 根下的脚本，就不会生成 Assembly-CSharp）直接跳过。
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!assemblyNames.Contains(assembly.GetName().Name))
                    continue;

                foreach (Type t in assembly.GetTypes())
                {
                    if (type.IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
                        gameProfiles.Add(t);
                }
            }
            return gameProfiles;
        }
    }
}