using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;

namespace ET
{
    public struct ModuleDataChange<T>
    {
        public int ModuleDataType;
        public T OldValue;
        public T NewValue;

        public ModuleDataChange(int moduleDataType, T oldValue, T newValue)
        {
            this.ModuleDataType = moduleDataType;
            this.OldValue = oldValue;
            this.NewValue = newValue;
        }
    }

    public class ModuleDataWatcherComponent : Singleton<ModuleDataWatcherComponent>, ISingletonAwake
    {
        private sealed class Subscription
        {
            public readonly SceneType SceneType;
            public readonly Delegate Handler;
            public bool Active = true;

            public Subscription(SceneType sceneType, Delegate handler)
            {
                this.SceneType = sceneType;
                this.Handler = handler;
            }
        }

        private readonly Dictionary<int, List<Subscription>> moduleDataWatchers = new();

        public void Awake()
        {
        }

        public UnRegister AddWatch<T>(int moduleDataType, SceneType sceneType, Action<Scene, ModuleDataChange<T>> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            if (!this.moduleDataWatchers.TryGetValue(moduleDataType, out var list))
            {
                list = new List<Subscription>();
                this.moduleDataWatchers.Add(moduleDataType, list);
            }

            var subscription = new Subscription(sceneType, handler);
            list.Add(subscription);

            return new UnRegister(() =>
            {
                if (!subscription.Active)
                {
                    return;
                }

                subscription.Active = false;
                list.Remove(subscription);
                if (list.Count == 0 && this.moduleDataWatchers.TryGetValue(moduleDataType, out var current) && ReferenceEquals(current, list))
                {
                    this.moduleDataWatchers.Remove(moduleDataType);
                }
            });
        }

        public void PostCollectionChanged(ICollection collection, NotifyCollectionChangedAction type, int eventName)
        {
            int oldCount = collection.Count;
            switch (type)
            {
                case NotifyCollectionChangedAction.Add:
                    oldCount--;
                    break;
                case NotifyCollectionChangedAction.Remove:
                    oldCount++;
                    break;
            }

            this.Run(Root.Instance.ActivateScene(), new ModuleDataChange<int>(eventName, oldCount, collection.Count));
        }

        public void Run<T>(Scene scene, ModuleDataChange<T> args)
        {
            if (!this.moduleDataWatchers.TryGetValue(args.ModuleDataType, out var list) || list.Count == 0)
            {
                return;
            }

            var snapshot = list.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                Subscription subscription = snapshot[i];
                if (!subscription.Active)
                {
                    continue;
                }

                if (!subscription.SceneType.HasFlag(scene.SceneType))
                {
                    continue;
                }

                if (subscription.Handler is Action<Scene, ModuleDataChange<T>> typedHandler)
                {
                    typedHandler(scene, args);
                }
                else
                {
                    Log.Error($"ModuleDataWatcher type mismatch for event {args.ModuleDataType}: handler={subscription.Handler.GetType().Name}, arg={typeof(T).Name}");
                }
            }
        }
    }
}
