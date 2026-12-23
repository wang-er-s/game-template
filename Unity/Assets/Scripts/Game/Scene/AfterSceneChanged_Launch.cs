namespace ET
{
    public static class AfterSceneChanged_Launch
    {
        public static async ETTask<bool> InitializeAsync(Scene scene)
        {
            EntityRef<Scene> sceneRef = scene;
            if (!await PlayerSessionBootstrap.StartAsync(scene))
            {
                return false;
            }

            Scene sceneAfterBoot = sceneRef;
            Scene root = sceneAfterBoot != null && !sceneAfterBoot.IsDisposed ? sceneAfterBoot.Root() : null;
            PlayerSaveComponent saveComp = root != null && !root.IsDisposed ? root.GetComponent<PlayerSaveComponent>() : null;
            if (sceneAfterBoot == null || sceneAfterBoot.IsDisposed || root == null || root.IsDisposed || saveComp == null || !saveComp.IsReady)
            {
                return false;
            }

            if (root.GetComponent<AudioSettingsSyncComponent>() == null)
            {
                root.AddComponent<AudioSettingsSyncComponent>();
            }

            LanguageSettingsSyncComponent langSync = root.GetComponent<LanguageSettingsSyncComponent>()
                ?? root.AddComponent<LanguageSettingsSyncComponent>();
            EntityRef<Scene> rootRef = root;
            await langSync.SyncFromPlayerAsync();

            Scene sceneAfterLang = sceneRef;
            Scene rootAfterLang = rootRef;
            if (sceneAfterLang == null || sceneAfterLang.IsDisposed || rootAfterLang == null || rootAfterLang.IsDisposed)
            {
                return false;
            }

            await SceneChangeHelper.SceneChangeTo(rootAfterLang, SceneType.C_Main);
            return true;
        }
    }
}
