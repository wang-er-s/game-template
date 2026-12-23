using System;
using UnityEngine;

namespace ET
{
    public class Init : MonoBehaviour
    {
        public static Init Instance { get; private set; }

        public static event Action<bool> ApplicationPaused;
        public static event Action ApplicationQuitting;

        private void Start()
        {
            Instance = this;
            this.StartAsync().NoContext();
        }

        private async ETTask StartAsync()
        {
            DontDestroyOnLoad(gameObject);

            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            ETTask.ExceptionHandler -= OnETTaskException;
            ETTask.ExceptionHandler += OnETTaskException;
            World.Instance.AddSingleton<TimeInfo>();

            await World.Instance.AddSingleton<ResourcesComponent>().CreatePackageAsync("DefaultPackage", true);

            CodeLoader codeLoader = World.Instance.AddSingleton<CodeLoader>();
            await codeLoader.DownloadAsync();

            codeLoader.Start();
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Log.Error(e.ExceptionObject.ToString());
        }

        private static void OnETTaskException(Exception e)
        {
            Log.Error(e.ToString());
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
                ETTask.ExceptionHandler -= OnETTaskException;
            }
        }

        private void Update()
        {
            World.Instance.Update();
        }

        private void LateUpdate()
        {
            World.Instance.LateUpdate();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            ApplicationPaused?.Invoke(pauseStatus);
        }

        private void OnApplicationQuit()
        {
            ApplicationQuitting?.Invoke();
            // World.Instance.Dispose();
        }

        public event Action DrawGizmos;

        private void OnDrawGizmos()
        {
            DrawGizmos?.Invoke();
        }
    }
}