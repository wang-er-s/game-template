namespace ET
{
    // 可以用来管理多个客户端场景，比如大世界会加载多块场景
    [ComponentOf(typeof(Scene))]
    public class CurrentScenesComponent: Entity, IAwake
    {
        private EntityRef<Scene> scene;

        public Scene Scene
        {
            get
            {
                return this.scene;
            }
            set
            {
                this.scene = value;
            }
        }

        public SceneType ReadySceneType { get; internal set; }

        public int SceneReadyVersion { get; internal set; }

        public bool IsGameReady
        {
            get
            {
                Scene current = this.scene;
                return this.ReadySceneType == SceneType.C_Game
                    && current != null
                    && !current.IsDisposed
                    && current.SceneType == SceneType.C_Game;
            }
        }

        void IAwake.Awake()
        {
            this.ReadySceneType = SceneType.None;
            this.SceneReadyVersion = 0;
        }
    }
    
    public static class RootExtends
    {
        public static Scene ActivateScene(this Root self)
        {
            return self.Scene.GetComponent<CurrentScenesComponent>().Scene;
        }
    }
}