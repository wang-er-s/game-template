using YIUIFramework;

namespace ET
{
    public static class Entry
    {
        public static void Init()
        {

        }

        public static void Start()
        {
            StartAsync().NoContext();
        }

        private static async ETTask StartAsync()
        {
            WinPeriod.Init();

            // 注册Entity序列化器
            EntitySerializeRegister.Init();
            World.Instance.AddSingleton<EventSystem>();
            World.Instance.AddSingleton<IdGenerater>();
            World.Instance.AddSingleton<ObjectPool>();
            World.Instance.AddSingleton<EntitySystem>();
            World.Instance.AddSingleton<EntitySystemSingleton>();
            World.Instance.AddSingleton<Root>();
            World.Instance.AddSingleton<NumericWatcherComponent>();
            World.Instance.AddSingleton<ModuleDataWatcherComponent>();

            EntityRef<Scene> rootRef = Root.Instance.Scene;

            await World.Instance.AddSingleton<ConfigLoader>().LoadAsync();

            Scene root = rootRef;
            if (root == null || root.IsDisposed)
            {
                return;
            }

            InitRootComponents(root);
            await InitClientAsync(root);

            root = rootRef;
            if (root == null || root.IsDisposed)
            {
                return;
            }

            PlayerSaveComponent saveComp = PlayerSaveBridge.Install(root);
            GMCommand.Register();
            if (saveComp == null || string.IsNullOrWhiteSpace(saveComp.SaveDirectory))
            {
                Log.Error("Startup blocked: PlayerSaveComponent is missing or not configured.");
                return;
            }

            SceneChangeHelper.SceneChangeTo(root, SceneType.C_Launch).NoContext();
        }

        private static void InitRootComponents(Scene root)
        {
            root.AddComponent<TimerComponent>();
            root.AddComponent<CoroutineLockComponent>();
            root.AddComponent<ObjectWait>();
        }

        private static async ETTask InitClientAsync(Scene root)
        {
            root.AddComponent<GlobalComponent>();
            root.AddComponent<ResourcesLoaderComponent>();
            root.AddComponent<SoundComponent>();
            root.AddComponent<CurrentScenesComponent>();
            World.Instance.AddSingleton<CameraMgrComponent>();

            // YIUI初始化
            YIUIBindHelper.InternalGameGetUIBindVoFunc = YIUICodeGenerated.YIUIBindProvider.Get;
            await root.AddComponent<YIUIMgrComponent>().Initialize();
        }
    }
}
