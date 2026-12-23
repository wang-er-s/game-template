using System;
using System.Collections.Generic;
using UnityEngine;

namespace ET
{
    public sealed class PrefabRefCollector : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public string Key;
            public UnityEngine.Object Asset;
        }

        public List<Entry> Entries = new List<Entry>();

        private Dictionary<string, UnityEngine.Object> cache;

        public T Get<T>(string key) where T : UnityEngine.Object
        {
            return this.TryGet(key, out T value) ? value : null;
        }

        public bool TryGet<T>(string key, out T value) where T : UnityEngine.Object
        {
            value = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            this.EnsureCache();
            if (!this.cache.TryGetValue(key, out UnityEngine.Object asset) || asset == null)
            {
                return false;
            }

            if (asset is T typed && typed != null)
            {
                value = typed;
                return true;
            }

            if (asset is GameObject go && go != null && typeof(Component).IsAssignableFrom(typeof(T)))
            {
                value = go.GetComponent(typeof(T)) as T;
                return value != null;
            }

            return false;
        }

        private void EnsureCache()
        {
            if (this.cache != null)
            {
                return;
            }

            int count = this.Entries != null ? this.Entries.Count : 0;
            this.cache = new Dictionary<string, UnityEngine.Object>(count, StringComparer.Ordinal);
            if (this.Entries == null)
            {
                return;
            }

            for (int i = 0; i < this.Entries.Count; i++)
            {
                Entry entry = this.Entries[i];
                if (string.IsNullOrEmpty(entry.Key))
                {
                    continue;
                }

                this.cache[entry.Key] = entry.Asset;
            }
        }

        private void OnDestroy()
        {
            this.cache?.Clear();
            this.cache = null;
        }
    }
}
