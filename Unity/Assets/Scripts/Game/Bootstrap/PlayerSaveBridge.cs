using System;
using UnityEngine;

namespace ET
{
    /// <summary>
    /// View 层极薄持久化桥接：向 Root 装配 PlayerSaveComponent，并转发 Unity 暂停/退出生命周期。
    /// </summary>
    public static class PlayerSaveBridge
    {
        [StaticField]
        internal static string SaveDirectoryOverride;

        [StaticField]
        private static PlayerSaveComponent installedComponent;

        [StaticField]
        private static long installedInstanceId;

        public static PlayerSaveComponent Install(Scene root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));

            Uninstall();

            string persistentRoot = string.IsNullOrWhiteSpace(SaveDirectoryOverride)
                ? Application.persistentDataPath
                : SaveDirectoryOverride;
            string saveDirectory = PersistenceStoragePaths.LocalPlayerSaveDirectory(persistentRoot);
            if (string.IsNullOrWhiteSpace(saveDirectory))
            {
                throw new InvalidOperationException("Save directory must not be empty.");
            }

            PlayerSaveComponent saveComp = root.GetComponent<PlayerSaveComponent>();
            if (saveComp == null)
            {
                saveComp = root.AddComponent<PlayerSaveComponent, string>(saveDirectory);
            }

            installedComponent = saveComp;
            installedInstanceId = saveComp.InstanceId;
            Init.ApplicationPaused += OnApplicationPaused;
            Init.ApplicationQuitting += OnApplicationQuit;
            return saveComp;
        }

        internal static void Uninstall()
        {
            Init.ApplicationPaused -= OnApplicationPaused;
            Init.ApplicationQuitting -= OnApplicationQuit;
            installedComponent = null;
            installedInstanceId = 0;
        }

        private static void OnApplicationPaused(bool paused)
        {
            PlayerSaveComponent saveComp = installedComponent;
            if (saveComp == null || saveComp.IsDisposed || saveComp.InstanceId != installedInstanceId)
            {
                Uninstall();
                return;
            }
            saveComp.OnApplicationPause(paused);
            if (!paused && saveComp.IsReady)
            {
                saveComp.Scene()?.GetComponent<TimeWheelComponent>()?.AlignNow();
            }
        }

        private static void OnApplicationQuit()
        {
            PlayerSaveComponent saveComp = installedComponent;
            if (saveComp == null || saveComp.IsDisposed || saveComp.InstanceId != installedInstanceId)
            {
                Uninstall();
                return;
            }
            saveComp.OnApplicationQuit();
            Uninstall();
        }
    }
}
