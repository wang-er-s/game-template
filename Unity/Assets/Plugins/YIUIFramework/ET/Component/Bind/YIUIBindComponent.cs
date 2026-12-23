using System;
using System.Collections.Generic;
using ET;
using UnityEngine.Events;
using YIUIFramework;

namespace ET
{
    [ComponentOf(typeof(YIUIComponent))]
    public class YIUIBindComponent : Entity, IAwake, IDestroy
    {
        void IAwake.Awake()
        {
        }

        protected ListComponent<IPool> clearables = ListComponent<IPool>.Create();
        private ListComponent<UnRegister> unregisters = ListComponent<UnRegister>.Create();

        #region Bind

        //单向绑定
        public void Bind<TComponent, TData>
        (TComponent component, ObservableProperty<TData> property, Action<TData> fieldChangeCb = null,
        Func<TData, TData> prop2CpntWrap = null) where TComponent : class
        {
            BindField<TComponent, TData> bind = ObjectPool.Instance.Fetch<BindField<TComponent, TData>>();
            bind.Reset(component, property, fieldChangeCb, null, BindType.OnWay, prop2CpntWrap, null);
            this.AddRecyclePool(bind);
        }

        //反向绑定
        public void RevertBind<TComponent, TData>
        (TComponent component, ObservableProperty<TData> property,
        UnityEvent<TData> componentEvent = null,
        Func<TData, TData> cpnt2PropWrap = null) where TComponent : class
        {
            BindField<TComponent, TData> bind = ObjectPool.Instance.Fetch<BindField<TComponent, TData>>();
            bind.Reset(component, property, null, componentEvent, BindType.Revert, null, cpnt2PropWrap);
            this.AddRecyclePool(bind);
        }

        //同类型双向绑定
        public void TwoWayBind<TComponent, TData>
        (TComponent component, ObservableProperty<TData> property,
        UnityEvent<TData> componentEvent = null,
        Action<TData> fieldChangeCb = null,
        Func<TData, TData> cpnt2PropWrap = null,
        Func<TData, TData> prop2CpntWrap = null) where TComponent : class
        {
            Bind(component, property, fieldChangeCb, prop2CpntWrap);
            RevertBind(component, property, componentEvent, cpnt2PropWrap);
        }

        //wrap不同类型单向绑定
        public void Bind<TComponent, TData, TResult>(TComponent component,
        ObservableProperty<TData> property, Func<TData, TResult> field2CpntConvert,
        Action<TResult> fieldChangeCb = null) where TComponent : class
        {
            ConvertBindField<TComponent, TData, TResult> bind = ObjectPool.Instance.Fetch<ConvertBindField<TComponent, TData, TResult>>();
            bind.Reset(component, property, fieldChangeCb, field2CpntConvert, null, null);
            this.AddRecyclePool(bind);
        }

        //wrap不同类型反向绑定
        public void RevertBind<TComponent, TData, TResult>(TComponent component,
        ObservableProperty<TData> property,
        Func<TResult, TData> cpnt2FieldConvert,
        UnityEvent<TResult> componentEvent = null) where TComponent : class
        {
            var bind = ObjectPool.Instance.Fetch<ConvertBindField<TComponent, TData, TResult>>();
            bind.Reset(component, property, null, null, cpnt2FieldConvert, componentEvent);
            this.AddRecyclePool(bind);
        }

        //不同类型双向绑定
        public void TwoWayBind<TComponent, TData, TViewEvent>
        (TComponent component, ObservableProperty<TData> property,
        Func<TViewEvent, TData> cpnt2FieldConvert, Func<TData, TViewEvent> field2CpntConvert,
        UnityEvent<TViewEvent> componentEvent = null, Action<TViewEvent> fieldChangeCb = null)
                where TComponent : class
        {
            Bind(component, property, field2CpntConvert, fieldChangeCb);
            RevertBind(component, property, cpnt2FieldConvert, componentEvent);
        }

        //绑定两个field
        public void Bind<TComponent, TData1, TData2, TResult>
        (TComponent component, ObservableProperty<TData1> property1, ObservableProperty<TData2> property2,
        Func<TData1, TData2, TResult> wrapFunc, Action<TResult> filedChangeCb = null)
                where TComponent : class
        {
            var bind = ObjectPool.Instance.Fetch<BindField<TComponent, TData1, TData2, TResult>>();
            bind.Reset(component, property1, property2, wrapFunc, filedChangeCb);
            this.AddRecyclePool(bind);
        }

        public void BindData<TData>(ObservableProperty<TData> property, Action<TData> cb)
        {
            this.AddUnRegister(property.AddListener(cb));
        }

        public void BindData<TData1, TData2>(ObservableProperty<TData1> property, ObservableProperty<TData2> property2,
        Action<TData1, TData2> cb)
        {
            this.AddUnRegister(property.AddListener(data1 => cb?.Invoke(data1, property2)));
            this.AddUnRegister(property2.AddListener(data2 => cb?.Invoke(property, data2)));
        }

        public void BindData<TData1, TData2, TData3>(ObservableProperty<TData1> property,
        ObservableProperty<TData2> property2, ObservableProperty<TData3> property3,
        Action<TData1, TData2, TData3> cb)
        {
            this.AddUnRegister(property.AddListener((data1) => cb?.Invoke(data1, property2, property3)));
            this.AddUnRegister(property2.AddListener((data2) => cb?.Invoke(property, data2, property3)));
            this.AddUnRegister(property3.AddListener((data3) => cb?.Invoke(property, property2, data3)));
        }

        //绑定command
        public void BindCommand<TComponent>
        (TComponent component, Action command, UnityEvent componentEvent = null,
        Func<Action, Action> wrapFunc = null) where TComponent : class
        {
            var bind = ObjectPool.Instance.Fetch<BindCommand<TComponent>>();
            bind.Reset(component, command, componentEvent, wrapFunc);
            this.AddRecyclePool(bind);
        }

        //绑定带参数的command
        public void BindCommand<TComponent, TData>
        (TComponent component, Action<TData> command, UnityEvent<TData> componentEvent = null,
        Func<Action<TData>, Action<TData>> wrapFunc = null) where TComponent : class
        {
            var bind = ObjectPool.Instance.Fetch<BindCommandWithPara<TComponent, TData>>();
            bind.Reset(component, command, componentEvent, wrapFunc);
            this.AddRecyclePool(bind);
        }

        // public void BindList<TComponent, TData>(TComponent component, ObservableList<TData> property,
        //     Action<TComponent, TData> onCreate = null, Action<TComponent, TData> onDestroy = null)
        //     where TComponent : Component
        // {
        //     BindList<TComponent, TData> bind;
        //     if (CacheBinds.Count > 0)
        //     {
        //         bind = (BindList<TComponent, TData>)CacheBinds.Dequeue();
        //     }
        //     else
        //     {
        //         bind = ObjectPool.Instance.Fetch<BindList<TComponent, TData>>();
        //         bind.Init(Container);
        //     }
        //
        //     bind.Reset(component, property, onCreate, onDestroy);
        //     AddClearable(bind);
        // }

        public void Reset()
        {
            foreach (var clearable in clearables)
            {
                ObjectPool.Instance.Recycle(clearable);
            }

            foreach (var unRegister in unregisters)
            {
                unRegister.Invoke();
            }

            unregisters.Clear();
            clearables.Clear();
        }

        public void AddRecyclePool(IPool pool)
        {
            clearables.Add(pool);
        }

        #endregion

        #region Alloc

        public void AddUnRegister(UnRegister unRegister)
        {
            if (unregisters == null)
                unregisters = ListComponent<UnRegister>.Create();
            unregisters.Add(unRegister);
        }

        public T AllocObservable<T>() where T : class, IObservable, IPool, new()
        {
            var result = ObjectPool.Instance.Fetch<T>();
            this.AddRecyclePool(result);
            return result;
        }

        public ObservableProperty<T> AllocProperty<T>(T val)
        {
            var result = ObjectPool.Instance.Fetch<ObservableProperty<T>>();
            result.Value = val;
            this.AddRecyclePool(result);
            return result;
        }

        void IDestroy.Destroy()
        {
            this.Reset();
            this.unregisters.Dispose();
            this.clearables.Dispose();
        }

        #endregion
    }
}