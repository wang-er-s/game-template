namespace ET
{
    // 管理根部的Scene
    public class Root : Singleton<Root>, ISingletonAwake, ISingletonReverseDispose
    {
        public Scene Scene { get; private set; }

        public void Awake()
        {
            this.Scene = new Scene(1, 1, SceneType.Root, "Root");
        }

        public override void Dispose()
        {
            if (this.IsDisposed())
            {
                return;
            }

            Scene scene = this.Scene;
            this.Scene = null;
            scene?.Dispose();
            base.Dispose();
        }
    }
}