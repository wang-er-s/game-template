using System;
using System.Collections.Generic;

namespace ET
{
    public class BaseAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public class StaticFieldAttribute : Attribute
    {
        public StaticFieldAttribute()
        {
        }
    }

    public interface IPool
    {
        bool IsFromPool { get; set; }
        void OnFree();
    }

    public class ObjectPool
    {
        public static ObjectPool Instance { get; } = new ObjectPool();

        public T Fetch<T>() where T : new()
        {
            return new T();
        }

        public void Recycle(object obj)
        {
            if (obj is IPool pool) pool.OnFree();
        }
    }

    public static class Log
    {
        public static void Error(string message)
        {
        }

        public static void Warning(string message)
        {
        }
    }

    public enum SceneType
    {
        None = 0,
        Main = 1,
        Battle = 2,
        All = 3,
    }

    public class Scene : Entity
    {
        public SceneType SceneType { get; set; }

        public Dictionary<Type, object> Components { get; } = new Dictionary<Type, object>();

        public void SetComponent<T>(T component) where T : class
        {
            this.Components[typeof(T)] = component;
        }

        public Entity AddComponent(Type type)
        {
            Entity component = (Entity)Activator.CreateInstance(type);
            this.Components[type] = component;
            if (component is IAwake awake)
            {
                awake.Awake();
            }
            return component;
        }

        public T AddComponent<T>() where T : Entity, IAwake, new()
        {
            T component = new T();
            this.Components[typeof(T)] = component;
            component.Awake();
            return component;
        }

        public T AddComponent<T, A>(A arg1) where T : Entity, IAwake<A>, new()
        {
            T component = new T();
            this.Components[typeof(T)] = component;
            component.Awake(arg1);
            return component;
        }

        public void RemoveComponent(Type type)
        {
            if (this.Components.TryGetValue(type, out object existing))
            {
                this.Components.Remove(type);
                if (existing is Entity entity)
                {
                    entity.Dispose();
                }
            }
        }

        public void RemoveComponent<T>() where T : Entity
        {
            this.RemoveComponent(typeof(T));
        }
    }

    public class Root
    {
        public static Root Instance { get; } = new Root();

        public Scene CurrentScene { get; set; } = new Scene();

        public Scene ActivateScene()
        {
            return this.CurrentScene;
        }
    }

    public interface ISingletonAwake
    {
        void Awake();
    }

    public abstract class Singleton<T> where T : new()
    {
        public static T Instance { get; } = new T();
    }

    public class CodeTypes
    {
        public static CodeTypes Instance { get; } = new CodeTypes();

        public HashSet<Type> GetTypes(Type attributeType)
        {
            return new HashSet<Type>();
        }
    }
}
