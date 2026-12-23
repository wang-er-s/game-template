using System;
using UnityEngine;
using YIUIFramework;

namespace ET
{
    public static partial class YIUIPanelComponentSystem
    {
        public static async ETTask<T> OpenViewAsync<T>(this YIUIPanelComponent self)
                where T : Entity
        {
            var view = await self.GetView<T>();
            if (view == null) return default;

            var success       = false;
            var component     = (T)view;
            var viewComponent = component.GetParent<YIUIComponent>().GetComponent<YIUIViewComponent>();
            await self.OpenViewBefore(view);

            try
            {
                success = await viewComponent.Open();
            }
            catch (Exception e)
            {
                Debug.LogError($"err={e.Message}{e.StackTrace}");
            }

            await self.OpenViewAfter(view, success);

            return component;
        }

        public static async ETTask<T> OpenViewAsync<T, P1>(this YIUIPanelComponent self, P1 p1)
                where T : Entity, IYIUIOpen<P1>
        {
            var view = await self.GetView<T>();
            if (view == null) return default;

            var success       = false;
            var component     = (T)view;
            var viewComponent = component.GetParent<YIUIComponent>().GetComponent<YIUIViewComponent>();
            await self.OpenViewBefore(view);

            try
            {
                success = await viewComponent.Open(p1);
            }
            catch (Exception e)
            {
                Debug.LogError($"err={e.Message}{e.StackTrace}");
            }

            await self.OpenViewAfter(view, success);

            return component;
        }

        public static async ETTask<T> OpenViewAsync<T, P1, P2>(this YIUIPanelComponent self, P1 p1, P2 p2)
                where T : Entity, IYIUIOpen<P1, P2>
        {
            var view = await self.GetView<T>();
            if (view == null) return default;

            var success       = false;
            var component     = (T)view;
            var viewComponent = component.GetParent<YIUIComponent>().GetComponent<YIUIViewComponent>();
            await self.OpenViewBefore(view);

            try
            {
                success = await viewComponent.Open(p1, p2);
            }
            catch (Exception e)
            {
                Debug.LogError($"err={e.Message}{e.StackTrace}");
            }

            await self.OpenViewAfter(view, success);

            return component;
        }

        public static async ETTask<T> OpenViewAsync<T, P1, P2, P3>(this YIUIPanelComponent self, P1 p1, P2 p2, P3 p3)
                where T : Entity, IYIUIOpen<P1, P2, P3>
        {
            var view = await self.GetView<T>();
            if (view == null) return default;

            var success       = false;
            var component     = (T)view;
            var viewComponent = component.GetParent<YIUIComponent>().GetComponent<YIUIViewComponent>();
            await self.OpenViewBefore(view);

            try
            {
                success = await viewComponent.Open(p1, p2, p3);
            }
            catch (Exception e)
            {
                Debug.LogError($"err={e.Message}{e.StackTrace}");
            }

            await self.OpenViewAfter(view, success);

            return component;
        }

        public static async ETTask<T> OpenViewAsync<T, P1, P2, P3, P4>(this YIUIPanelComponent self, P1 p1, P2 p2, P3 p3, P4 p4)
                where T : Entity, IYIUIOpen<P1, P2, P3, P4>
        {
            var view = await self.GetView<T>();
            if (view == null) return default;

            var success       = false;
            var component     = (T)view;
            var viewComponent = component.GetParent<YIUIComponent>().GetComponent<YIUIViewComponent>();
            await self.OpenViewBefore(view);

            try
            {
                success = await viewComponent.Open(p1, p2, p3, p4);
            }
            catch (Exception e)
            {
                Debug.LogError($"err={e.Message}{e.StackTrace}");
            }

            await self.OpenViewAfter(view, success);

            return component;
        }

        public static async ETTask<T> OpenViewAsync<T, P1, P2, P3, P4, P5>(this YIUIPanelComponent self, P1 p1, P2 p2, P3 p3, P4 p4, P5 p5)
                where T : Entity, IYIUIOpen<P1, P2, P3, P4, P5>
        {
            var view = await self.GetView<T>();
            if (view == null) return default;

            var success       = false;
            var component     = (T)view;
            var viewComponent = component.GetParent<YIUIComponent>().GetComponent<YIUIViewComponent>();
            await self.OpenViewBefore(view);

            try
            {
                success = await viewComponent.Open(p1, p2, p3, p4, p5);
            }
            catch (Exception e)
            {
                Debug.LogError($"err={e.Message}{e.StackTrace}");
            }

            await self.OpenViewAfter(view, success);

            return component;
        }
    }
}