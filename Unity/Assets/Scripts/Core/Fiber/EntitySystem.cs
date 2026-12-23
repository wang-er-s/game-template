using System;
using System.Collections.Generic;

namespace ET
{
    public partial class EntitySystem : Singleton<EntitySystem>, ISingletonAwake, ISingletonUpdate, ISingletonLateUpdate
    {
        private readonly Queue<EntityRef<Entity>>[] queues = new Queue<EntityRef<Entity>>[InstanceQueueIndex.Max];

        public void Awake()
        {
            for (int i = 0; i < this.queues.Length; i++)
            {
                this.queues[i] = new Queue<EntityRef<Entity>>();
            }
        }

        public virtual void RegisterSystem(Entity component)
        {
            Type type = component.GetType();

            foreach (KeyValuePair<Type, int> instanceQueueIndex in InstanceQueueIndex.InstanceQueueMapDic)
            {
                if (instanceQueueIndex.Key.IsAssignableFrom(type))
                {
                    this.queues[instanceQueueIndex.Value].Enqueue(component);
                }
            }

            TypeSystems.OneTypeSystems oneTypeSystems = EntitySystemSingleton.Instance.TypeSystems.GetOneTypeSystems(type);
            if (oneTypeSystems == null)
            {
                return;
            }

            for (int i = 0; i < oneTypeSystems.QueueFlag.Length; ++i)
            {
                if (!oneTypeSystems.QueueFlag[i])
                {
                    continue;
                }

                this.queues[i].Enqueue(component);
            }
        }

        public Queue<EntityRef<Entity>> GetQueueEntities(int queueIndex)
        {
            return this.queues[queueIndex];
        }

        public void Update()
        {
            Queue<EntityRef<Entity>> startQueue = EntitySystemSingleton.Instance?.StartQueue;
            if (startQueue != null)
            {
                while (startQueue.Count > 0)
                {
                    Entity startEntity = startQueue.Dequeue();
                    if (startEntity == null || startEntity.IsDisposed)
                    {
                        continue;
                    }

                    if (startEntity is not IStart start)
                    {
                        continue;
                    }

                    try
                    {
                        start.Start();
                    }
                    catch (Exception e)
                    {
                        Log.Error(e.ToString());
                    }
                }
            }

            Queue<EntityRef<Entity>> queue = this.queues[InstanceQueueIndex.Update];
            int count = queue.Count;
            while (count-- > 0)
            {
                Entity component = queue.Dequeue();
                if (component == null)
                {
                    continue;
                }

                if (component.IsDisposed)
                {
                    continue;
                }

                if (component is not IUpdate update)
                {
                    continue;
                }

                queue.Enqueue(component);
                try
                {
                    try
                    {
                        update.Update();
                    }
                    catch (Exception e)
                    {
                        Log.Error(e.ToString());
                    }
                }
                catch (Exception e)
                {
                    throw new Exception($"entity system update fail: {component.GetType().FullName}", e);
                }

            }
        }

        public void LateUpdate()
        {
            Queue<EntityRef<Entity>> queue = this.queues[InstanceQueueIndex.LateUpdate];
            int count = queue.Count;
            while (count-- > 0)
            {
                Entity component = queue.Dequeue();
                if (component == null)
                {
                    continue;
                }

                if (component.IsDisposed)
                {
                    continue;
                }

                if (component is not ILateUpdate lateUpdate)
                {
                    continue;
                }

                queue.Enqueue(component);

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