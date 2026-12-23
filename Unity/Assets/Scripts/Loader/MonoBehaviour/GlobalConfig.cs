using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ET
{
    public class GlobalConfig : ScriptableObject
    {
        private static List<GlobalConfig> _configs = new List<GlobalConfig>();

        public static T Load<T>() where T : GlobalConfig
        {
            foreach (var conf in _configs)
            {
                if (conf is T result)
                    return result;
            }

            var path = $"Config/{typeof(T).Name}";
            T config = Resources.Load(path, typeof(T)) as T;
#if UNITY_EDITOR
            if (config == null)
            {
                Directory.CreateDirectory($"{ApplicationHelper.AssetsRoot}/Resources/Config");
                config = CreateInstance(typeof(T)) as T;
                UnityEditor.AssetDatabase.CreateAsset(config, "Assets/Resources/" + path + ".asset");
                UnityEditor.AssetDatabase.SaveAssets();
                UnityEditor.AssetDatabase.Refresh();
            }
#endif
            _configs.Add(config);
            return config;
        }

#if UNITY_EDITOR
        public void Save()
        {
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssets();
            UnityEditor.AssetDatabase.Refresh();
        }
#endif
    }
}