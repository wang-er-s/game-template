namespace ET
{
    public static class AfterSceneChanged_Main
    {
        public static async ETTask<bool> InitializeAsync(Scene scene)
        {
            Scene root = scene != null ? scene.Root() : null;
            if (root == null || root.IsDisposed)
            {
                Log.Error("C_Main blocked: Root scene is missing or disposed.");
                return false;
            }

            PlayerSaveComponent saveComp = root.GetComponent<PlayerSaveComponent>();
            if (saveComp == null || !saveComp.IsReady)
            {
                Log.Error("C_Main blocked: PlayerSaveComponent is not ready.");
                return false;
            }

            return await GoToGameAsync(scene);
        }

        private static async ETTask<bool> GoToGameAsync(Scene scene)
        {
            EntityRef<Scene> sceneRef = scene;
            Scene root = scene != null ? scene.Root() : null;
            EntityRef<Scene> rootRef = root;
            if (root == null || root.IsDisposed)
            {
                return false;
            }

            TimerComponent timer = root.GetComponent<TimerComponent>();
            if (timer == null)
            {
                Log.Error("C_Game blocked: TimerComponent is missing.");
                return false;
            }

            await timer.WaitFrameAsync();

            Scene currentScene = sceneRef;
            Scene currentRoot = rootRef;
            if (currentScene == null || currentScene.IsDisposed || currentRoot == null || currentRoot.IsDisposed)
            {
                return false;
            }

            PlayerSaveComponent saveComp = currentRoot.GetComponent<PlayerSaveComponent>();
            if (saveComp == null || !saveComp.IsReady)
            {
                Log.Error("C_Game blocked: PlayerSaveComponent is not ready.");
                return false;
            }

            await SceneChangeHelper.SceneChangeTo(currentRoot, SceneType.C_Game);
            return true;
        }
    }
}
