using System;

namespace ET
{
    public interface IObservable
    {
        void AddRawListener(Action<object> listener);
        object RawValue { get; }
        Type RawType { get; }
        void InitRawValueWithoutCb(object val);
        void ForceTrigger();
    }

    public struct UnRegister
    {
        private Action action;

        public UnRegister(Action action)
        {
            this.action = action;
        }

        public void Invoke()
        {
            action();
        }
    }

    public interface IObservable<T> : IObservable
    {
        T TValue { get; set; }
        void AddTListener(Action<T> listener);
    }
}