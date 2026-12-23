using System;
using System.Collections.Generic;

namespace ET
{
    public class World: IDisposable
    {
        [StaticField]
        private static World instance;

        [StaticField]
        public static World Instance
        {
            get
            {
                return instance ??= new World();
            }
        }

        private readonly Stack<Type> stack = new();
        private readonly Dictionary<Type, ASingleton> singletons = new();
        [StaticField]
        private readonly Queue<ASingleton> updates = new Queue<ASingleton>();
        [StaticField]
        private readonly Queue<ASingleton> lateUpdates = new Queue<ASingleton>();
        
        private World()
        {
        }
        
        public void Dispose()
        {
            instance = null;
            
            lock (this)
            {
                while (this.stack.Count > 0)
                {
                    Type type = this.stack.Pop();
                    if (this.singletons.Remove(type, out ASingleton singleton))
                    {
                        singleton.Dispose();
                    }
                }

                // dispose剩下的singleton，主要为了把instance置空
                foreach (var kv in this.singletons)
                {
                    kv.Value.Dispose();
                }

                this.singletons.Clear();
                this.updates.Clear();
                this.lateUpdates.Clear();
            }
        }

        public T AddSingleton<T>() where T : ASingleton, ISingletonAwake, new()
        {
            T singleton = new();
            singleton.Awake();

            AddSingleton(singleton);
            return singleton;
        }
        
        public T AddSingleton<T, A>(A a) where T : ASingleton, ISingletonAwake<A>, new()
        {
            T singleton = new();
            singleton.Awake(a);

            AddSingleton(singleton);
            return singleton;
        }
        
        public T AddSingleton<T, A, B>(A a, B b) where T : ASingleton, ISingletonAwake<A, B>, new()
        {
            T singleton = new();
            singleton.Awake(a, b);

            AddSingleton(singleton);
            return singleton;
        }
        
        public T AddSingleton<T, A, B, C>(A a, B b, C c) where T : ASingleton, ISingletonAwake<A, B, C>, new()
        {
            T singleton = new();
            singleton.Awake(a, b, c);

            AddSingleton(singleton);
            return singleton;
        }

        public void AddSingleton(ASingleton singleton)
        {
            lock (this)
            {
                Type type = singleton.GetType();
                if (singleton is ISingletonReverseDispose)
                {
                    this.stack.Push(type);
                }
                if (singleton is ISingletonUpdate)
                {
                    updates.Enqueue(singleton);
                }
                if (singleton is ISingletonLateUpdate)
                {
                    lateUpdates.Enqueue(singleton);
                }

                if (this.singletons.ContainsKey(type))
                {
                    Log.Error("不能重复注册" + type.Name);
                }
                singletons[type] = singleton;
            }

            singleton.Register();
        }
        
        public void Update()
        {
            int count = updates.Count;
            while (count-- > 0)
            {
                ASingleton singleton = updates.Dequeue();
                if (singleton.IsDisposed())
                {
                    continue;
                }

                if (singleton is not ISingletonUpdate update)
                {
                    continue;
                }

                singleton.Register();
                updates.Enqueue(singleton);
                try
                {
                    update.Update();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
        
        public void LateUpdate()
        {
            int count = lateUpdates.Count;
            while (count-- > 0)
            {
                ASingleton singleton = lateUpdates.Dequeue();
                
                if (singleton.IsDisposed())
                {
                    continue;
                }

                if (singleton is not ISingletonLateUpdate lateUpdate)
                {
                    continue;
                }
                
                lateUpdates.Enqueue(singleton);
                try
                {
                    lateUpdate.LateUpdate();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}