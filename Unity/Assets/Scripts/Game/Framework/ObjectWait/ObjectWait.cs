using System;
using System.Collections.Generic;

namespace ET
{
    public static class WaitTypeError
    {
        public const int Success = 0;
        public const int Destroy = 1;
        public const int Cancel = 2;
        public const int Timeout = 3;
    }

    public interface IWaitType
    {
        int Error
        {
            get;
            set;
        }
    }

    [EntitySystemOf(typeof(ObjectWait))]
    [FriendOf(typeof(ObjectWait))]
    public static partial class ObjectWaitSystem
    {
        [EntitySystem]
        public static void Awake(this ObjectWait self)
        {
            if (self.tcss.Count > 0)
            {
                foreach (ListComponent<object> list in self.tcss.Values)
                {
                    list.Dispose();
                }
                self.tcss.Clear();
            }
        }

        [EntitySystem]
        public static void Destroy(this ObjectWait self)
        {
            if (self.tcss.Count == 0)
            {
                return;
            }

            using ListComponent<ListComponent<object>> lists = ListComponent<ListComponent<object>>.Create(self.tcss.Values);
            self.tcss.Clear();
            foreach (ListComponent<object> list in lists)
            {
                using (list)
                {
                    foreach (object v in list)
                    {
                        ((IDestroyRun)v).SetResult();
                    }
                }
            }
        }

        private interface IDestroyRun
        {
            void SetResult();
        }

        private class ResultCallback<K> : ETObject, IDestroyRun where K : struct, IWaitType
        {
            private ETTask<K> tcs;

            public ResultCallback()
            {
                this.tcs = ETTask<K>.Create(true);
            }

            public bool IsDisposed
            {
                get
                {
                    return this.tcs == null;
                }
            }

            public ETTask<K> Task => this.tcs;

            public void SetResult(K k)
            {
                var t = this.tcs;
                if (t == null)
                {
                    return;
                }
                this.tcs = null;
                t.SetResult(k);
            }

            public void SetResult()
            {
                var t = this.tcs;
                if (t == null)
                {
                    return;
                }
                this.tcs = null;
                t.SetResult(new K() { Error = WaitTypeError.Destroy });
            }
        }

        public static async ETTask<T> Wait<T>(this ObjectWait self, ETCancellationToken cancellationToken = null) where T : struct, IWaitType
        {
            if (cancellationToken?.IsCancel() == true)
            {
                return new T() { Error = WaitTypeError.Cancel };
            }

            if (self.IsDisposed)
            {
                return new T() { Error = WaitTypeError.Destroy };
            }

            ResultCallback<T> tcs = new ResultCallback<T>();
            Type type = typeof(T);
            self.Add(type, tcs);
            ETTask<T> task = tcs.Task;

            void CancelAction()
            {
                if (self.Remove(type, tcs))
                {
                    tcs.SetResult(new T() { Error = WaitTypeError.Cancel });
                }
            }

            T ret;
            try
            {
                cancellationToken?.Add(CancelAction);
                ret = await task;
            }
            finally
            {
                cancellationToken?.Remove(CancelAction);
            }
            return ret;
        }

        public static async ETTask<T> Wait<T>(this ObjectWait self, int timeout, ETCancellationToken cancellationToken = null) where T : struct, IWaitType
        {
            if (cancellationToken?.IsCancel() == true)
            {
                return new T() { Error = WaitTypeError.Cancel };
            }

            if (self.IsDisposed)
            {
                return new T() { Error = WaitTypeError.Destroy };
            }

            if (timeout <= 0)
            {
                return new T() { Error = WaitTypeError.Timeout };
            }

            ResultCallback<T> tcs = new ResultCallback<T>();
            Type type = typeof(T);
            self.Add(type, tcs);
            ETTask<T> task = tcs.Task;

            EntityRef<ObjectWait> selfRef = self;
            async ETTask WaitTimeout()
            {
                await self.Root().GetComponent<TimerComponent>().WaitAsync(timeout, cancellationToken);
                if (cancellationToken?.IsCancel() == true)
                {
                    return;
                }
                if (tcs.IsDisposed)
                {
                    return;
                }

                ObjectWait current = selfRef;
                if (current == null || current.IsDisposed)
                {
                    return;
                }

                if (current.Remove(type, tcs))
                {
                    tcs.SetResult(new T() { Error = WaitTypeError.Timeout });
                }
            }

            WaitTimeout().NoContext();

            void CancelAction()
            {
                if (self.Remove(type, tcs))
                {
                    tcs.SetResult(new T() { Error = WaitTypeError.Cancel });
                }
            }

            T ret;
            try
            {
                cancellationToken?.Add(CancelAction);
                ret = await task;
            }
            finally
            {
                cancellationToken?.Remove(CancelAction);
            }
            return ret;
        }

        public static void Notify<T>(this ObjectWait self, T obj) where T : struct, IWaitType
        {
            Type type = typeof(T);
            if (!self.tcss.Remove(type, out ListComponent<object> tcsList))
            {
                return;
            }

            using (tcsList)
            {
                foreach (var tcs in tcsList)
                {
                    ((ResultCallback<T>)tcs).SetResult(obj);
                }
            }
        }

        private static bool Remove(this ObjectWait self, Type type, object obj)
        {
            if (!self.tcss.TryGetValue(type, out ListComponent<object> list))
            {
                return false;
            }

            bool removed = list.Remove(obj);
            if (list.Count == 0)
            {
                self.tcss.Remove(type);
                list.Dispose();
            }
            return removed;
        }


        private static void Add(this ObjectWait self, Type type, object obj)
        {
            if (self.tcss.TryGetValue(type, out ListComponent<object> list))
            {
                list.Add(obj);
            }
            else
            {
                self.tcss.Add(type, ListComponent<object>.Create(obj));
            }
        }
    }

    [ComponentOf]
    public class ObjectWait : Entity, IAwake, IDestroy
    {
        public Dictionary<Type, ListComponent<object>> tcss = new();

        void IAwake.Awake()
        {
            this.Awake();
        }

        void IDestroy.Destroy()
        {
            this.Destroy();
        }
    }
}