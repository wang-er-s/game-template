using System;
using ET;
using UnityEngine;

namespace YIUIFramework
{
    public class BaseWrapper<T> : IWrapper, IFieldChangeCb<bool> where T : class
    {
        protected T Component;

        Action<bool> IFieldChangeCb<bool>.GetFieldChangeCb()
        {
            if (Component is Component component) return (value) => component.gameObject.SetActive(value);
            if (Component is GameObject go) return value => go.SetActive(value);
            return null;
        }

        public virtual void Init(object component)
        {
            Component = component as T;
        }

        public bool IsFromPool { get; set; }
        public virtual void OnFree()
        {
            Component = null;
        }
    }

    public interface IWrapper : IPool
    {
        void Init(object component);
    }
}