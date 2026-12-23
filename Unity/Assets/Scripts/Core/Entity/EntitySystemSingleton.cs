using System;
using System.Collections.Generic;

namespace ET
{
    public class EntitySystemSingleton: Singleton<EntitySystemSingleton>, ISingletonAwake
    {
        public TypeSystems TypeSystems { get; private set; }
        public Queue<EntityRef<Entity>> StartQueue = new Queue<EntityRef<Entity>>();

        public void Awake()
        {
            this.TypeSystems = new TypeSystems(InstanceQueueIndex.Max);

            foreach (Type type in CodeTypes.Instance.GetTypes(typeof (EntitySystemAttribute)))
            {
                SystemObject obj = (SystemObject)Activator.CreateInstance(type);

                if (obj is ISystemType iSystemType)
                {
                    TypeSystems.OneTypeSystems oneTypeSystems = this.TypeSystems.GetOrCreateOneTypeSystems(iSystemType.Type());
                    oneTypeSystems.Map.Add(iSystemType.SystemType(), obj);
                    int index = iSystemType.GetInstanceQueueIndex();
                    if (index > InstanceQueueIndex.None && index < InstanceQueueIndex.Max)
                    {
                        oneTypeSystems.QueueFlag[index] = true;
                    }
                }
            }
        }

        public void Serialize(Entity component)
        {
            if (component is not ISerialize serialize)
            {
                return;
            }

            try
            {
                serialize.Serialize();
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }

        public void Deserialize(Entity component)
        {
            if (component is not IDeserialize deserialize)
            {
                return;
            }

            try
            {
                deserialize.Deserialize();
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }

        // GetComponentSystem
        public void GetComponentSys(Entity entity, Type type)
        {
            if (entity is not IGetComponentSys getComponentSys)
            {
                return;
            }

            try
            {
                getComponentSys.GetComponentSys(type);
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }
        
        private void Start(Entity entity)
        {
            if (entity is IStart)
            {
                this.StartQueue.Enqueue(entity);
            }
        }
        
        public void Awake(Entity component)
        {
            Start(component);
            
            if (component is not IAwake awake)
            {
                return;
            }

            try
            {
                awake.Awake();
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }

        public void Awake<P1>(Entity component, P1 p1)
        {
            Start(component);
            
            if (component is not IAwake<P1> awake)
            {
                return;
            }
            
            try
            {
                awake.Awake(p1);
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }

        public void Awake<P1, P2>(Entity component, P1 p1, P2 p2)
        {
            Start(component);
            
            if (component is not IAwake<P1, P2> awake)
            {
                return;
            }
            
            try
            {
                awake.Awake(p1, p2);
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }

        public void Awake<P1, P2, P3>(Entity component, P1 p1, P2 p2, P3 p3)
        {
            Start(component);
            
            if (component is not IAwake<P1, P2, P3> awake)
            {
                return;
            }
            
            try
            {
                awake.Awake(p1, p2, p3);
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }

        public void Destroy(Entity component)
        {
            if (component is not IDestroy destroy)
            {
                return;
            }

            try
            {
                destroy.Destroy();
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }
    }
}