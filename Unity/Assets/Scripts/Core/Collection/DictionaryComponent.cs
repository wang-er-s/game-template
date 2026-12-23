using System;
using System.Collections.Generic;

namespace ET
{
    public class DictionaryComponent<K, V> : Dictionary<K, V>, IDisposable, IPool
    {
        public static DictionaryComponent<K, V> Create()
        {
            return ObjectPool.Instance.Fetch<DictionaryComponent<K, V>>();
        }

        public void Dispose()
        {
            if (this.Count > 64) // 超过64，让gc回收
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

        public void AddRange(Dictionary<K, V> openData)
        {
            foreach (var item in openData)
            {
                this.Add(item.Key, item.Value);
            }
        }
    }
}