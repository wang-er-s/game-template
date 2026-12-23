using System;

namespace ET
{
    /// <summary>
    /// Root 场景上的单机存档持久化组件：管理已激活的 PlayerDataStore、500ms 定时刷盘、退避重试与暂停/退出刷盘。
    /// 绝不声明委托字段（ET0010），也不引用 UnityEngine、业务模块或场景切换逻辑以保持 Persistence 纯 C# 可测。
    /// </summary>
    [ComponentOf(typeof(Scene))]
    public class PlayerSaveComponent : Entity, IAwake<string>, IDestroy
    {
        internal const long FlushIntervalMs = 500;

        private string saveDirectory;
        private PlayerDataStore store;
        private bool isReady;
        private bool isQuitting;
        private long flushTimerId;
        private int consecutiveFlushFailures;
        private int skippedTicks;

        public bool IsReady => this.isReady && !this.IsDisposed && this.store != null && this.store.IsLoaded && !this.store.IsDisposed;
        public string SaveDirectory => this.saveDirectory;
        public PlayerDataStore Store => this.store;
        internal bool IsQuitting => this.isQuitting;

        void IAwake<string>.Awake(string directory)
        {
            this.saveDirectory = null;
            this.store = null;
            this.isReady = false;
            this.isQuitting = false;
            this.flushTimerId = 0;
            this.consecutiveFlushFailures = 0;
            this.skippedTicks = 0;

            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("Save directory must not be empty.", nameof(directory));
            }

            this.saveDirectory = directory;
        }

        internal bool Activate(PlayerDataStore loadedStore)
        {
            if (loadedStore == null || loadedStore.IsDisposed || !loadedStore.IsLoaded)
            {
                return false;
            }
            if (this.IsDisposed || this.isReady || this.isQuitting)
            {
                return false;
            }

            Scene root = this.Scene();
            if (root == null || root.IsDisposed || !ReferenceEquals(root.GetComponent<PlayerSaveComponent>(), this))
            {
                return false;
            }

            if (!this.StartAutoFlush())
            {
                return false;
            }

            this.store = loadedStore;
            this.isReady = true;
            this.consecutiveFlushFailures = 0;
            this.skippedTicks = 0;
            return true;
        }

        internal void Deactivate()
        {
            this.ResetRuntime();
        }

        public void OnApplicationPause(bool paused)
        {
            if (!paused || !this.IsReady)
            {
                return;
            }
            this.TryFlushNow();
        }

        public void OnApplicationQuit()
        {
            if (this.IsDisposed)
            {
                return;
            }
            this.isQuitting = true;
            if (!this.IsReady)
            {
                return;
            }
            this.TryFlushNow();
        }

        internal void OnFlushTimerTick()
        {
            if (!this.IsReady || !this.store.HasDirtySlots())
            {
                this.skippedTicks = 0;
                return;
            }

            if (this.consecutiveFlushFailures > 0)
            {
                int backoffTicks = 1 << Math.Min(this.consecutiveFlushFailures - 1, 4);
                if (this.skippedTicks < backoffTicks)
                {
                    this.skippedTicks++;
                    return;
                }
                this.skippedTicks = 0;
            }

            this.TryFlushNow();
        }

        private bool StartAutoFlush()
        {
            if (this.IsDisposed)
            {
                return false;
            }

            this.StopAutoFlush();
            Scene root = this.Scene();
            TimerComponent timer = root != null && !root.IsDisposed ? root.GetComponent<TimerComponent>() : null;
            if (timer == null)
            {
                return false;
            }

            long timerId = timer.NewRepeatedTimer(FlushIntervalMs, TimerInvokeType.PlayerDataFlushTimer, this);
            if (timerId == 0)
            {
                return false;
            }

            this.flushTimerId = timerId;
            return true;
        }

        private void StopAutoFlush()
        {
            long timerId = this.flushTimerId;
            this.flushTimerId = 0;
            if (timerId == 0)
            {
                return;
            }

            Scene root = this.Scene();
            if (root != null && !root.IsDisposed)
            {
                root.GetComponent<TimerComponent>()?.Remove(ref timerId);
            }
        }

        public bool TryFlushNow()
        {
            if (!this.IsReady || this.store.IsFlushing)
            {
                return false;
            }
            if (!this.store.HasDirtySlots())
            {
                this.consecutiveFlushFailures = 0;
                this.skippedTicks = 0;
                return true;
            }

            bool succeeded = this.store.FlushAll();
            if (succeeded)
            {
                this.consecutiveFlushFailures = 0;
                this.skippedTicks = 0;
            }
            else
            {
                this.consecutiveFlushFailures++;
            }
            return succeeded;
        }

        private void ResetRuntime()
        {
            this.isReady = false;
            this.consecutiveFlushFailures = 0;
            this.skippedTicks = 0;
            this.StopAutoFlush();

            PlayerDataStore current = this.store;
            this.store = null;
            if (current != null && !current.IsDisposed)
            {
                current.Dispose();
            }
        }

        void IDestroy.Destroy()
        {
            this.ResetRuntime();
        }
    }

    [Invoke(TimerInvokeType.PlayerDataFlushTimer)]
    public class PlayerDataFlushTimerHandler : ATimer<PlayerSaveComponent>
    {
        protected override void Run(PlayerSaveComponent saveComponent)
        {
            if (saveComponent == null || saveComponent.IsDisposed)
            {
                return;
            }
            saveComponent.OnFlushTimerTick();
        }
    }
}
