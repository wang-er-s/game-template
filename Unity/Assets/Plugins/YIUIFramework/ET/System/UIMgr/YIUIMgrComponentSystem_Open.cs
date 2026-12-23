using System;
using UnityEngine;
using YIUIFramework;

namespace ET
{
    public static partial class YIUIMgrComponentSystem
    {
        internal static async ETTask<T> OpenPanelAsync<T>(this YIUIMgrComponent self, Entity scene = null)
                where T : Entity, IAwake, IYIUIOpen
        {
            var info = await self.OpenPanelStartAsync(self.GetPanelName<T>(), scene ?? self);
            if (info == null) return default;

            var success   = false;
            var component = (T)info.OwnerUIEntity;
            await self.OpenPanelBefore(info);

            try
            {
                success = await info.UIPanel.Open();
            }
            catch (Exception e)
            {
                Debug.LogError($"panel={info.ResName}, err={e.Message}{e.StackTrace}");
            }

            await self.OpenPanelAfter(info, success);

            return success? component : null;
        }

        internal static async ETTask<T> OpenPanelAsync<T, P1>(this YIUIMgrComponent self, Entity scene, P1 p1)
                where T : Entity, IYIUIOpen<P1>
        {
            var info = await self.OpenPanelStartAsync(self.GetPanelName<T>(), scene ?? self);
            if (info == null) return default;

            var success   = false;
            var component = (T)info.OwnerUIEntity;
            await self.OpenPanelBefore(info);

            try
            {
                success = await info.UIPanel.Open(p1);
            }
            catch (Exception e)
            {
                Debug.LogError($"panel={info.ResName}, err={e.Message}{e.StackTrace}");
            }

            await self.OpenPanelAfter(info, success);

            return success? component : null;
        }

        internal static async ETTask<T> OpenPanelAsync<T, P1, P2>(this YIUIMgrComponent self, Entity scene, P1 p1, P2 p2)
                where T : Entity, IYIUIOpen<P1, P2>
        {
            var info = await self.OpenPanelStartAsync(self.GetPanelName<T>(), scene ?? self);
            if (info == null) return default;

            var success   = false;
            var component = (T)info.OwnerUIEntity;
            await self.OpenPanelBefore(info);

            try
            {
                success = await info.UIPanel.Open(p1, p2);
            }
            catch (Exception e)
            {
                Debug.LogError($"panel={info.ResName}, err={e.Message}{e.StackTrace}");
            }

            await self.OpenPanelAfter(info, success);

            return success? component : null;
        }

        internal static async ETTask<T> OpenPanelAsync<T, P1, P2, P3>(this YIUIMgrComponent self, Entity scene, P1 p1, P2 p2, P3 p3)
                where T : Entity, IYIUIOpen<P1, P2, P3>
        {
            var info = await self.OpenPanelStartAsync(self.GetPanelName<T>(), scene ?? self);
            if (info == null) return default;

            var success   = false;
            var component = (T)info.OwnerUIEntity;
            await self.OpenPanelBefore(info);

            try
            {
                success = await info.UIPanel.Open(p1, p2, p3);
            }
            catch (Exception e)
            {
                Debug.LogError($"panel={info.ResName}, err={e.Message}{e.StackTrace}");
            }

            await self.OpenPanelAfter(info, success);

            return success? component : null;
        }

        internal static async ETTask<T> OpenPanelAsync<T, P1, P2, P3, P4>(this YIUIMgrComponent self, Entity scene, P1 p1, P2 p2, P3 p3, P4 p4)
                where T : Entity, IYIUIOpen<P1, P2, P3, P4>
        {
            var info = await self.OpenPanelStartAsync(self.GetPanelName<T>(), scene ?? self);
            if (info == null) return default;

            var success   = false;
            var component = (T)info.OwnerUIEntity;
            await self.OpenPanelBefore(info);

            try
            {
                success = await info.UIPanel.Open(p1, p2, p3, p4);
            }
            catch (Exception e)
            {
                Debug.LogError($"panel={info.ResName}, err={e.Message}{e.StackTrace}");
            }

            await self.OpenPanelAfter(info, success);

            return success? component : null;
        }

        internal static async ETTask<T> OpenPanelAsync<T, P1, P2, P3, P4, P5>(this YIUIMgrComponent self, Entity scene, P1 p1, P2 p2, P3 p3, P4 p4, P5 p5)
                where T : Entity, IYIUIOpen<P1, P2, P3, P4, P5>
        {
            var info = await self.OpenPanelStartAsync(self.GetPanelName<T>(), scene ?? self);
            if (info == null) return default;

            var success   = false;
            var component = (T)info.OwnerUIEntity;
            await self.OpenPanelBefore(info);

            try
            {
                success = await info.UIPanel.Open(p1, p2, p3, p4, p5);
            }
            catch (Exception e)
            {
                Debug.LogError($"panel={info.ResName}, err={e.Message}{e.StackTrace}");
            }

            await self.OpenPanelAfter(info, success);

            return success? component : null;
        }
    }
}