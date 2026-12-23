namespace ET
{
    public static class AfterSceneChanged_Game
    {
        public static async ETTask<bool> InitializeAsync(Scene scene)
        {
            EntityRef<Scene> sceneRef = scene;
            await ETTask.CompletedTask;

            Scene currentScene = sceneRef;
            if (currentScene == null || currentScene.IsDisposed)
            {
                Log.Error("C_Game blocked: Scene is missing or disposed.");
                return false;
            }

            Scene root = currentScene.Root();
            if (root == null || root.IsDisposed)
            {
                Log.Error("C_Game blocked: Root scene is missing or disposed.");
                return false;
            }

            PlayerSaveComponent saveComp = root.GetComponent<PlayerSaveComponent>();
            if (saveComp == null || saveComp.IsDisposed || !saveComp.IsReady)
            {
                Log.Error("C_Game blocked: PlayerSaveComponent is not ready.");
                return false;
            }

            YIUIRootComponent yiuiRoot = currentScene.GetComponent<YIUIRootComponent>();
            if (yiuiRoot == null || yiuiRoot.IsDisposed)
            {
                Log.Error("C_Game blocked: YIUIRootComponent is missing or disposed.");
                return false;
            }

            ResourcesLoaderComponent resourcesLoader = currentScene.GetComponent<ResourcesLoaderComponent>();
            if (resourcesLoader == null || resourcesLoader.IsDisposed)
            {
                Log.Error("C_Game blocked: ResourcesLoaderComponent is missing or disposed.");
                return false;
            }

            return true;
        }
    }
}
