using System;

namespace ET
{
    public interface ISingletonReverseDispose
    {
    }

    public abstract class ASingleton : DisposeObject
    {
        internal abstract void Register();
        public abstract bool IsDisposed();
    }

    public abstract class Singleton<T> : ASingleton where T : Singleton<T>
    {
        private bool isDisposed;

        [StaticField]
        private static T instance;

        [StaticField]
        public static T Instance
        {
            get
            {
#if UNITY_EDITOR
                if (instance == null && !UnityEngine.Application.isPlaying)
                {
                    instance = Activator.CreateInstance<T>();
                    if (instance is ISingletonAwake singletonAwake)
                    {
                        singletonAwake.Awake();
                    }
                }
#endif
                return instance;
            }
            private set
            {
                instance = value;
            }
        }

        internal override void Register()
        {
            Instance = (T)this;
        }

        public override bool IsDisposed()
        {
            return this.isDisposed;
        }

        protected virtual void Destroy()
        {
        }

        public override void Dispose()
        {
            if (this.isDisposed)
            {
                return;
            }

            this.isDisposed = true;

            this.Destroy();

            Instance = null;
        }
    }
}