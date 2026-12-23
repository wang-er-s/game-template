using System.Collections.Generic;

namespace ET
{
    [ComponentOf(typeof(Scene))]
    public class SceneReadyComponent : Entity, IAwake, IDestroy
    {
        private readonly List<ETTask<bool>> waiters = new List<ETTask<bool>>();

        public bool IsReady { get; private set; }

        public bool IsFailed { get; private set; }

        void IAwake.Awake()
        {
            this.IsReady = false;
            this.IsFailed = false;
            this.waiters.Clear();
        }

        void IDestroy.Destroy()
        {
            this.IsReady = false;
            this.CompleteWaiters(false);
        }

        public ETTask<bool> WaitReadyAsync()
        {
            if (this.IsDisposed || this.IsFailed)
            {
                return CreateCompleted(false);
            }

            if (this.IsReady)
            {
                return CreateCompleted(true);
            }

            ETTask<bool> waiter = ETTask<bool>.Create(false);
            this.waiters.Add(waiter);
            return waiter;
        }

        public void MarkReady()
        {
            if (this.IsDisposed || this.IsReady || this.IsFailed)
            {
                return;
            }

            this.IsReady = true;
            this.CompleteWaiters(true);
        }

        public void MarkFailed()
        {
            if (this.IsDisposed || this.IsReady || this.IsFailed)
            {
                return;
            }

            this.IsFailed = true;
            this.CompleteWaiters(false);
        }

        private void CompleteWaiters(bool result)
        {
            if (this.waiters.Count == 0)
            {
                return;
            }

            ETTask<bool>[] snapshot = new ETTask<bool>[this.waiters.Count];
            this.waiters.CopyTo(snapshot);
            this.waiters.Clear();

            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i].SetResult(result);
            }
        }

        private static ETTask<bool> CreateCompleted(bool result)
        {
            ETTask<bool> task = ETTask<bool>.Create(false);
            task.SetResult(result);
            return task;
        }
    }
}
