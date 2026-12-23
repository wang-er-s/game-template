using System;
using System.Collections.Generic;

namespace ET
{
    public class ListComponent<T>: List<T>, IDisposable, IPool
    {
        public ListComponent()
        {
        }
        
        public static ListComponent<T> Create()
        {
            return ObjectPool.Instance.Fetch<ListComponent<T>>();
        }
        
        public static ListComponent<T> Create(T value)
        {
            var result = Create();
            result.Add(value);
            return result;
        } 
        
        public static ListComponent<T> Create(T value1, T value2)
        {
            var result = Create();
            result.Add(value1);
            result.Add(value2);
            return result;
        } 
        
        public static ListComponent<T> Create(T value1, T value2, T value3)
        {
            var result = Create();
            result.Add(value1);
            result.Add(value2);
            result.Add(value3);
            return result;
        } 

        public static ListComponent<T> Create(IEnumerable<T> collection)
        {
            var result = Create();
            result.AddRange(collection);
            return result;
        }
        
        public override string ToString()
        {
            return $"[ {string.Join(" | ", this)} ]";
        }

        public void Dispose()
        {
            if (this.Capacity > 64) // 超过64，让gc回收
            {
                return;
            }
            ObjectPool.Instance.Recycle(this);
        }

        bool IPool.IsFromPool { get; set; }
        void IPool.OnFree()
        {
            this.Clear();
        }
    }
}