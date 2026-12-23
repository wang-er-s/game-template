using System.IO;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public static class ToolsEditor
    {
        [MenuItem("Tools/清除资源缓存")]
        public static void ClearResourceCache()
        {
            // 只清理 YooAsset 下载/沙箱资源缓存，不递归删除整个 persistentDataPath，保留 saves/ 本地存档。
            DeleteDirectoryIfExists(Path.Combine(Application.persistentDataPath, "YooAsset"));
            DeleteDirectoryIfExists(Path.Combine(Application.temporaryCachePath, "YooAsset"));
        }

        [MenuItem("Tools/删除本地玩家存档")]
        public static void DeleteLocalPlayerSave()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("禁止删除", "游戏运行中禁止删除本地存档，请先停止运行。", "确定");
                return;
            }
            if (!EditorUtility.DisplayDialog("删除本地玩家存档", "将删除 saves/player_local 本地存档，无法恢复。是否继续？", "删除", "取消"))
            {
                return;
            }

            string localSaveDirectory = PersistenceStoragePaths.LocalPlayerSaveDirectory(Application.persistentDataPath);
            DeleteDirectoryIfExists(localSaveDirectory);
        }

        private static void DeleteDirectoryIfExists(string path)
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
    }
}