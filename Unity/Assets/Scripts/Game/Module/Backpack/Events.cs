using System;

namespace ET
{
    public struct BackpackUpdateEvent : IDisposable
    {
        private DictionaryComponent<long, int> id2Count;

        internal DictionaryComponent<long, int> RawId2Count => this.id2Count;

        public DictionaryComponent<long, int> Id2Count
        {
            get
            {
                if (this.id2Count == null)
                {
                    this.id2Count = DictionaryComponent<long, int>.Create();
                }

                return this.id2Count;
            }
        }

        public bool NeedUITIps;

        /// <summary>
        /// merge 后会把Dispose
        /// </summary>
        /// <param name="other"></param>
        public void MergeFrom(BackpackUpdateEvent other)
        {
            if (other.id2Count != null)
            {
                var target = this.Id2Count;
                foreach (var item in other.id2Count)
                {
                    if (target.ContainsKey(item.Key))
                    {
                        target[item.Key] += item.Value;
                    }
                    else
                    {
                        target.Add(item.Key, item.Value);
                    }
                }
            }

            if (other.NeedUITIps)
            {
                this.NeedUITIps = true;
            }

            other.Dispose();
        }

        public void Dispose()
        {
            if (this.id2Count != null)
            {
                this.id2Count.Dispose();
                this.id2Count = null;
            }
        }
    }

    [Event(SceneType.All)]
    public class BackpackUpdateEvent_BackpackModuleHandler : AEvent<Scene, BackpackUpdateEvent>
    {
        protected override ETTask Run(Scene scene, BackpackUpdateEvent a)
        {
            // EventSystem.Publish/PublishAsync 会在所有处理器结束后自动调用 IDisposable.Dispose 回收
            var id2Count = a.RawId2Count;
            if (id2Count == null || id2Count.Count == 0)
            {
                return ETTask.CompletedTask;
            }

            var backpackModule = scene.Root().GetComponent<BackpackModule>();
            if (backpackModule == null)
            {
                return ETTask.CompletedTask;
            }

            foreach (var item in id2Count)
            {
                backpackModule.UpdateByConfigId(item.Key, item.Value);
            }

            return ETTask.CompletedTask;
        }
    }
}