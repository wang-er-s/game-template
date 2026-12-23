using System;
using System.Collections.Generic;

namespace ET
{
    public abstract class Entity
    {
        public long InstanceId { get; set; } = 1;
        public bool IsDisposed => this.InstanceId == 0;

        public void Dispose()
        {
            if (this.IsDisposed)
            {
                return;
            }
            this.InstanceId = 0;
            if (this is IDestroy destroy)
            {
                destroy.Destroy();
            }
        }
    }

    public struct EntityRef<T> where T : Entity
    {
        private readonly long instanceId;
        private readonly T entity;

        private EntityRef(T t)
        {
            this.entity = t;
            this.instanceId = t != null ? t.InstanceId : 0;
        }

        public static implicit operator EntityRef<T>(T t) => new EntityRef<T>(t);

        public static implicit operator T(EntityRef<T> r) =>
            r.entity != null && r.instanceId != 0 && r.entity.InstanceId == r.instanceId ? r.entity : null;
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class UniqueIdAttribute : Attribute
    {
        public int Min;
        public int Max;

        public UniqueIdAttribute(int min = 0, int max = int.MaxValue)
        {
            this.Min = min;
            this.Max = max;
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class InvokeAttribute : Attribute
    {
        public long Type;

        public InvokeAttribute(long type = 0)
        {
            this.Type = type;
        }
    }

    public abstract class ATimer<T> where T : class
    {
        protected abstract void Run(T t);

        public void Trigger(T t)
        {
            this.Run(t);
        }
    }

    [ComponentOf(typeof(Scene))]
    public sealed class TimerComponent : Entity
    {
        public sealed class RepeatedTimerEntry
        {
            public long Id;
            public long IntervalMs;
            public int Type;
            public object Args;
            public bool Removed;
        }

        private long nextId = 1;
        public bool ForceReturnZero { get; set; }
        public List<RepeatedTimerEntry> Entries { get; } = new List<RepeatedTimerEntry>();

        public long NewRepeatedTimer(long time, int type, object args)
        {
            if (this.ForceReturnZero || time < 100)
            {
                return 0;
            }
            long id = this.nextId++;
            this.Entries.Add(new RepeatedTimerEntry
            {
                Id = id,
                IntervalMs = time,
                Type = type,
                Args = args,
            });
            return id;
        }

        public bool Remove(ref long id)
        {
            long target = id;
            id = 0;
            if (target == 0)
            {
                return false;
            }
            for (int i = 0; i < this.Entries.Count; i++)
            {
                if (this.Entries[i].Id == target && !this.Entries[i].Removed)
                {
                    this.Entries[i].Removed = true;
                    return true;
                }
            }
            return false;
        }

        public int ActiveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < this.Entries.Count; i++)
                {
                    if (!this.Entries[i].Removed) count++;
                }
                return count;
            }
        }
    }

    public interface IAwake
    {
        void Awake();
    }

    public interface IAwake<A>
    {
        void Awake(A arg1);
    }

    public interface IDestroy
    {
        void Destroy();
    }

    public class ComponentOfAttribute : Attribute
    {
        public Type Type;

        public ComponentOfAttribute(Type type = null)
        {
            this.Type = type;
        }
    }

    public class S_LoginInfo
    {
        public string Token;
        public string PlayerId;
        public string PersonaId;
    }

    public sealed class IdGenerater
    {
        public static IdGenerater Instance { get; } = new IdGenerater();
        private long nextId = 10000;

        public long GenerateId()
        {
            this.nextId++;
            return this.nextId;
        }
    }

    public static class Stage3BEntityExtensions
    {
        public static Scene Root(this Entity entity)
        {
            return ET.Root.Instance.ActivateScene();
        }

        public static Scene Scene(this Entity entity)
        {
            return ET.Root.Instance.ActivateScene();
        }

        public static T GetComponent<T>(this Scene scene) where T : class
        {
            return scene.Components.TryGetValue(typeof(T), out object component) ? component as T : null;
        }
    }
}
