using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// UI各种事件
    /// </summary>
    public static partial class YIUIEventSystem
    {
        //向目标场景发送UI事件
        public static async ETTask UIEvent<P1>(this Scene scene, P1 message) where P1 : struct
        {
            await UIEvent(scene.SceneType, message);
        }

        //P1 = 消息类型 = 如:YIUIEventPanelOpenBefore
        public static async ETTask UIEvent<P1>(SceneType sceneType, P1 message) where P1 : struct
        {
            var queue = EntitySystem.Instance.Queues[InstanceQueueIndex.UIEvent];
            int count = queue.Count;
            if (count <= 0) return;

            using ListComponent<ETTask> list = ListComponent<ETTask>.Create();
            while (count-- > 0)
            {
                Entity component = queue.Dequeue();
                if (component == null)
                {
                    continue;
                }

                if (component.IsDisposed)
                {
                    continue;
                }

                queue.Enqueue(component);

                if (!sceneType.HasSameFlag(component.IScene.SceneType))
                {
                    continue;
                }

                var iEventSystems = EntitySystemSingleton.Instance.TypeSystems.GetSystems(component.GetType(), typeof(IYIUIEventSystem<P1>));
                if (iEventSystems == null)
                {
                    continue;
                }

                foreach (IYIUIEventSystem<P1> iEventSystem in iEventSystems)
                {
                    list.Add(iEventSystem.Run(component, message));
                }
            }

            try
            {
                await ETTaskHelper.WaitAll(list);
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
            }
        }
    }
}