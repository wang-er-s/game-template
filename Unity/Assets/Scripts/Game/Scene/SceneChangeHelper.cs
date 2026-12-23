namespace ET
{
    public static class SceneChangeHelper
    {
        // 场景切换协程
        public static async ETTask SceneChangeTo(Scene root, SceneType sceneType, object data = null)
        {
            if (root == null || root.IsDisposed)
            {
                Log.Error("SceneChangeTo blocked: Root scene is missing or disposed.");
                return;
            }

            CurrentScenesComponent currentScenesComponent = root.GetComponent<CurrentScenesComponent>();
            if (currentScenesComponent == null || currentScenesComponent.IsDisposed)
            {
                Log.Error("SceneChangeTo blocked: CurrentScenesComponent is missing or disposed.");
                return;
            }

            currentScenesComponent.ReadySceneType = SceneType.None;
            currentScenesComponent.Scene?.Dispose(); // 删除之前的CurrentScene，创建新的
            Scene currentScene = Create(sceneType, currentScenesComponent);
            Log.Debug("创建新场景: " + currentScene.SceneType);

            SceneReadyComponent readyComp = currentScene.AddComponent<SceneReadyComponent>();
            InstallCommonComponents(currentScene);

            EntityRef<Scene> currentSceneRef = currentScene;
            EntityRef<CurrentScenesComponent> currentScenesRef = currentScenesComponent;
            EntityRef<SceneReadyComponent> readyCompRef = readyComp;

            bool ready = true;
            switch (currentScene.SceneType)
            {
                case SceneType.C_Launch:
                    ready = await AfterSceneChanged_Launch.InitializeAsync(currentScene);
                    break;
                case SceneType.C_Main:
                    ready = await AfterSceneChanged_Main.InitializeAsync(currentScene);
                    break;
                case SceneType.C_Game:
                    ready = await AfterSceneChanged_Game.InitializeAsync(currentScene);
                    break;
            }

            Scene resolvedScene = currentSceneRef;
            CurrentScenesComponent resolvedCurrentScenes = currentScenesRef;
            SceneReadyComponent resolvedReady = readyCompRef;

            if (ready
                && resolvedScene != null && !resolvedScene.IsDisposed
                && resolvedCurrentScenes != null && !resolvedCurrentScenes.IsDisposed
                && resolvedCurrentScenes.Scene == resolvedScene
                && resolvedReady != null && !resolvedReady.IsDisposed)
            {
                resolvedCurrentScenes.ReadySceneType = resolvedScene.SceneType;
                resolvedCurrentScenes.SceneReadyVersion++;
                resolvedReady.MarkReady();
            }
            else if (resolvedReady != null && !resolvedReady.IsDisposed)
            {
                resolvedReady.MarkFailed();
            }
        }

        private static void InstallCommonComponents(Scene scene)
        {
            scene.AddComponent<YIUIRootComponent>();
            var res = scene.AddComponent<ResourcesLoaderComponent>();
            scene.AddComponent<PrefabPool, ResourcesLoaderComponent>(res);
        }

        private static Scene Create(SceneType sceneType, CurrentScenesComponent currentScenesComponent)
        {
            var id = IdGenerater.Instance.GenerateId();
            Scene currentScene = EntitySceneFactory.CreateScene(currentScenesComponent, id, id, sceneType, sceneType.ToString());
            currentScenesComponent.Scene = currentScene;
            return currentScene;
        }
    }
}