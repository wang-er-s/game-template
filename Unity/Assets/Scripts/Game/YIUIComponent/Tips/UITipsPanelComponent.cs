using System;
using System.Collections.Generic;
using UnityEngine;
using YIUIFramework;

namespace ET
{
    /// <summary>
    /// 公共弹窗界面
    /// </summary>
    public partial class UITipsPanelComponent : Entity, IYIUIInitialize, IYIUIOpen<Type, Entity>, IYIUIEvent<EventPutTipsView>, IDestroy
    {
        public Dictionary<Type, ObjAsyncCache<EntityRef<Entity>>> _AllPool         = new();
        public int                                                _RefCount        = 0;
        public Dictionary<Type, float>                            _AllPoolLastTime = new();
        public float                                              _AutoDestroyTime = 60f; //(暂定X秒没人使用自动摧毁)
        private readonly HashSet<long>                            _ClosingViews    = new();
        private readonly HashSet<long>                            _PooledViews     = new();

        void IYIUIInitialize.Init()
        {
        }

        async ETTask<bool> IYIUIOpen<Type, Entity>.OnOpen(Type uiType, Entity parent)
        {
            if (uiType == null)
            {
                return false;
            }

            EntityRef<UITipsPanelComponent> selfRef = this;
            if (!this._AllPool.TryGetValue(uiType, out var objCache))
            {
                EntityRef<Entity> parentRef = parent;
                objCache = new ObjAsyncCache<EntityRef<Entity>>(async () =>
                {
                    UITipsPanelComponent current = selfRef;
                    if (current == null || current.IsDisposed)
                    {
                        return default;
                    }

                    return await current.OnCreateViewRenderer(uiType, parentRef);
                });
                this._AllPool.Add(uiType, objCache);
            }

            this._AllPoolLastTime[uiType] = Time.time;
            Entity view = await objCache.Get();
            UITipsPanelComponent self = selfRef;
            if (self == null || self.IsDisposed)
            {
                if (view != null && !view.IsDisposed)
                {
                    view.Parent?.Dispose();
                }

                return false;
            }

            if (view == null)
            {
                return false;
            }

            long viewInstanceId = view.InstanceId;
            self._PooledViews.Remove(viewInstanceId);

            var uiComponent = view.GetParent<YIUIComponent>();
            var viewComponent = uiComponent?.GetComponent<YIUIViewComponent>();
            if (viewComponent == null)
            {
                self._PooledViews.Add(viewInstanceId);
                objCache.Put(view);
                return false;
            }

            uiComponent.OwnerRectTransform.SetAsLastSibling();
            self.CheckAllPoolTips();

            EntityRef<Entity> viewRef = view;
            self._RefCount += 1;
            bool opened = false;
            try
            {
                opened = await viewComponent.Open();
            }
            finally
            {
                if (!opened)
                {
                    UITipsPanelComponent currentSelf = selfRef;
                    Entity currentView = viewRef;
                    if (currentSelf != null && !currentSelf.IsDisposed)
                    {
                        bool alreadyHandled = currentSelf._ClosingViews.Contains(viewInstanceId) || currentSelf._PooledViews.Contains(viewInstanceId);
                        if (!alreadyHandled)
                        {
                            currentSelf.DecrementRefCount();
                            if (currentView != null && !currentView.IsDisposed)
                            {
                                if (currentSelf._AllPool.TryGetValue(uiType, out var currentPool))
                                {
                                    currentSelf._AllPoolLastTime[uiType] = Time.time;
                                    currentSelf._PooledViews.Add(currentView.InstanceId);
                                    currentPool.Put(currentView);
                                }
                                else
                                {
                                    currentView.Parent?.Dispose();
                                }
                            }
                        }
                    }
                    else if (currentView != null && !currentView.IsDisposed)
                    {
                        currentView.Parent?.Dispose();
                    }
                }
            }

            if (!opened)
            {
                return false;
            }

            self = selfRef;
            if (self == null || self.IsDisposed)
            {
                Entity currentView = viewRef;
                if (currentView != null && !currentView.IsDisposed)
                {
                    currentView.Parent?.Dispose();
                }

                return false;
            }

            return true;
        }

        void IDestroy.Destroy()
        {
            foreach (var objCache in this._AllPool.Values)
            {
                objCache.Clear((obj) => { ((Entity)obj)?.Parent?.Dispose(); });
            }

            this._AllPool.Clear();
            this._AllPoolLastTime.Clear();
            this._ClosingViews.Clear();
            this._PooledViews.Clear();
            this._RefCount = 0;
        }

        internal async ETTask OnPutTipsView(EventPutTipsView message)
        {
            EntityRef<UITipsPanelComponent> selfRef = this;
            var result = await this.PutTips(message.View, message.Tween);
            UITipsPanelComponent self = selfRef;
            if (self == null || self.IsDisposed)
            {
                return;
            }

            if (result)
            {
                self.CheckRefCount();
            }
        }

        //对象池的实例化过程
        private ETTask<Entity> OnCreateViewRenderer(Type uiType, Entity parent)
        {
            return YIUIFactory.InstantiateAsync(uiType, parent ?? YIUIMgrComponent.Inst.Root, this.UIBase.OwnerRectTransform);
        }

        //回收
        private async ETTask<bool> PutTips(Entity view, bool tween = true)
        {
            if (view == null)
            {
                Debug.LogError($"null对象 请检查");
                return false;
            }

            if (view.IsDisposed)
            {
                return false;
            }

            var uiType = view.GetType();
            if (!this._AllPool.ContainsKey(uiType))
            {
                Debug.LogError($"没有这个对象池 请检查 {uiType}");
                return false;
            }

            var uiComponent = view.GetParent<YIUIComponent>();
            if (uiComponent == null)
            {
                Debug.LogError($"{uiType.Name} 实例化的对象非 YIUIComponent");
                return false;
            }

            var viewComponent = uiComponent.GetComponent<YIUIViewComponent>();
            if (viewComponent == null)
            {
                Debug.LogError($"{uiType.Name} 实例化的对象非 YIUIViewComponent");
                return false;
            }

            long viewInstanceId = view.InstanceId;
            if (this._PooledViews.Contains(viewInstanceId) || !this._ClosingViews.Add(viewInstanceId))
            {
                return false;
            }

            EntityRef<UITipsPanelComponent> selfRef = this;
            EntityRef<Entity> viewRef = view;
            try
            {
                await viewComponent.CloseAsync(tween);
            }
            finally
            {
                UITipsPanelComponent currentSelf = selfRef;
                if (currentSelf != null && !currentSelf.IsDisposed)
                {
                    currentSelf._ClosingViews.Remove(viewInstanceId);
                }
            }

            UITipsPanelComponent self = selfRef;
            Entity currentView = viewRef;
            if (self == null || self.IsDisposed)
            {
                if (currentView != null && !currentView.IsDisposed)
                {
                    currentView.Parent?.Dispose();
                }

                return false;
            }

            if (currentView == null || currentView.IsDisposed)
            {
                self.DecrementRefCount();
                return true;
            }

            if (!self._AllPool.TryGetValue(uiType, out var pool))
            {
                currentView.Parent?.Dispose();
                self.DecrementRefCount();
                return true;
            }

            self._AllPoolLastTime[uiType] = Time.time;
            self._PooledViews.Add(currentView.InstanceId);
            pool.Put(currentView);
            self.DecrementRefCount();
            return true;
        }

        private void DecrementRefCount()
        {
            if (this._RefCount > 0)
            {
                this._RefCount -= 1;
            }
        }

        //检查引用计数 如果<=0 就自动关闭UI
        private void CheckRefCount()
        {
            if (this._RefCount > 0) return;

            this._RefCount = 0;
            this.UIPanel.Close();
        }

        //清理超过一定时间没有使用的Tips对象池
        private void CheckAllPoolTips()
        {
            var time = Time.time;
            foreach (var uiType in this._AllPoolLastTime.Keys)
            {
                if (time - this._AllPoolLastTime[uiType] > this._AutoDestroyTime)
                {
                    if (this._AllPool.TryGetValue(uiType, out var objCache))
                    {
                        objCache.Clear((obj) =>
                        {
                            Entity entity = obj;
                            if (entity != null)
                            {
                                this._PooledViews.Remove(entity.InstanceId);
                                entity.Parent?.Dispose();
                            }
                        });
                    }

                    this._AllPoolLastTime.Remove(uiType);
                    break;
                }
            }
        }
    }

    public sealed class UITipsPanelEventPutTipsViewSystem : YIUIEventSystem<UITipsPanelComponent, EventPutTipsView>
    {
        protected override async ETTask YIUIEvent(UITipsPanelComponent self, EventPutTipsView message)
        {
            await self.OnPutTipsView(message);
        }
    }

    /// <summary>
    /// 通用弹窗view关闭事件
    /// </summary>
    public struct EventPutTipsView
    {
        public Entity View;  //View实例
        public bool   Tween; //关闭时是否可触发动画
    }
}
