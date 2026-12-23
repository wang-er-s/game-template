using System;
using System.Collections.Specialized;

namespace YIUIFramework
{
    public interface IBindList<T>
    {
        Action<NotifyCollectionChangedAction, T, int> GetBindListFunc();
    }
}