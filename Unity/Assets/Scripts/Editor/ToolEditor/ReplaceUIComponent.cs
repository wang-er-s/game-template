using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ET;
using Sirenix.Utilities;
using TMPro;
using UnityEditor;
using UnityEngine;

public class ReplaceUIComponent
{
    [MenuItem("Tools/UI/批量修改 CustomButton 参数")]
    private static void Replace()
    {
        if (Selection.assetGUIDs == null || Selection.assetGUIDs.Length == 0)
        {
            EditorUtility.DisplayDialog("提示", "请先选中一个文件夹！", "确定");
            return;
        }

        var selectPath = AssetDatabase.GUIDToAssetPath(Selection.assetGUIDs[0]);
        if (string.IsNullOrEmpty(selectPath) || !AssetDatabase.IsValidFolder(selectPath))
        {
            EditorUtility.DisplayDialog("提示", "请选择一个有效的文件夹！", "确定");
            return;
        }

        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { selectPath });
        int count = 0;

        foreach (var prefab in prefabs)
        {
            var path = AssetDatabase.GUIDToAssetPath(prefab);

            // 跳过 Prefabs 文件夹内的
            if (path.Contains("/Prefabs/"))
                continue;

            if (ReplaceUIComponentInPrefab(path))
                count++;
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("完成", $"已处理 {count} 个 Prefab。", "确定");
    }

    private static bool ReplaceUIComponentInPrefab(string path)
    {
        var prefabInstance = PrefabUtility.LoadPrefabContents(path);
        if (prefabInstance == null)
        {
            Debug.LogError($"无法加载 Prefab: {path}");
            return false;
        }

        var tmps = prefabInstance.GetComponentsInChildren<YIUIFramework.CustomButton>(true);
        var field = typeof(YIUIFramework.CustomButton).GetField("doubleClickIntervalTime", BindingFlags.NonPublic | BindingFlags.Instance);

        bool modified = false;

        foreach (var tmp in tmps)
        {
            var val = (float)field.GetValue(tmp);
            if (val > 0.15f)
            {
                field.SetValue(tmp, 0.15f);
                EditorUtility.SetDirty(tmp);
                modified = true;
            }
        }

        if (modified)
        {
            PrefabUtility.SaveAsPrefabAsset(prefabInstance, path);
            Debug.Log($"已修改: {path}");
        }

        PrefabUtility.UnloadPrefabContents(prefabInstance);
        return modified;
    }
}