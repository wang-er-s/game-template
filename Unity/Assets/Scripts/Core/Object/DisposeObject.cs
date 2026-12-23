using System;
using System.ComponentModel;

namespace ET
{
    public abstract class DisposeObject : ETObject, IDisposable, ISupportInitialize
    {
        public virtual void Dispose()
        {
        }

        public virtual void BeginInit()
        {
        }

        public virtual void EndInit()
        {
        }
    }

    public interface IPool
    {
        bool IsFromPool
        {
            get;
            set;
        }

        void OnFree();
    }
}