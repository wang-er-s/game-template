using System.Collections.Generic;
using UnityEngine;
using YIUIFramework;

namespace ET
{
    [ComponentOf]
    public class YIUIResCacheComponent : Entity, IAwake, IDestroy
    {
        private ListComponent<Object> resCache;
        private Dictionary<int, int> requestVersions;

        void IAwake.Awake()
        {
        }

        public void AddRes(Object res)
        {
            if (res == null)
            {
                return;
            }

            this.resCache ??= ListComponent<Object>.Create();
            if (this.resCache.Contains(res))
            {
                YIUILoadHelper.Release(res);
                return;
            }

            this.resCache.Add(res);
        }

        public int NextRequestVersion(int targetId)
        {
            this.requestVersions ??= new Dictionary<int, int>();
            this.requestVersions.TryGetValue(targetId, out int version);
            version++;
            this.requestVersions[targetId] = version;
            return version;
        }

        public bool IsLatestRequest(int targetId, int version)
        {
            return this.requestVersions != null
                && this.requestVersions.TryGetValue(targetId, out int current)
                && current == version;
        }

        void IDestroy.Destroy()
        {
            if (this.requestVersions != null)
            {
                this.requestVersions.Clear();
                this.requestVersions = null;
            }

            ListComponent<Object> list = this.resCache;
            if (list == null)
            {
                return;
            }

            this.resCache = null;
            try
            {
                foreach (var res in list)
                {
                    if (res != null)
                    {
                        YIUILoadHelper.Release(res);
                    }
                }
            }
            finally
            {
                list.Dispose();
            }
        }
    }
}