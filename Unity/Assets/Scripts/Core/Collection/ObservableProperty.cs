using System;

namespace ET
{
    public class ObservableProperty<T> : IObservable, IObservable<T>, IPool, IDisposable
    {
        public static ObservableProperty<T> Create(T value = default)
        {
            var res = ObjectPool.Instance.Fetch<ObservableProperty<T>>();
            res._value = value;
            return res;
        }

        private event Action<T> OnValueChanged;
        private event Action<ObservableProperty<T>> OnFree;

        private T _value;
        public T Value
        {
            get => _value;
            set
            {
                if (Equals(this._value, value)) return;
                this._value = value;
                ValueChanged(this._value);
            }
        }

        public void SetValueWithoutCall(T val)
        {
            _value = val;
        }

        private void ValueChanged(T newValue)
        {
            OnValueChanged?.Invoke(newValue);
        }

        public UnRegister AddListener(Action<T> changeAction)
        {
            changeAction(_value);
            OnValueChanged += changeAction;
            UnRegister result = new UnRegister(() => RemoveListener(changeAction));
            return result;
        }

        public UnRegister AddListenerWithoutCall(Action<T> changeAction)
        {
            OnValueChanged += changeAction;
            UnRegister result = new UnRegister(() => RemoveListener(changeAction));
            return result;
        }

        public void RemoveListener(Action<T> changeAction)
        {
            OnValueChanged -= changeAction;
        }

        public override string ToString()
        {
            return _value != null ? _value.ToString() : "null";
        }

        void IObservable.AddRawListener(Action<object> listener)
        {
            OnValueChanged += obj => listener(obj);
        }

        public UnRegister AddOnFreeListener(Action<ObservableProperty<T>> listener)
        {
            OnFree += listener;
            return new UnRegister(() => OnFree -= listener);
        }

        public void RemoveOnFreeListener(Action<ObservableProperty<T>> listener)
        {
            OnFree -= listener;
        }

        object IObservable.RawValue => _value;
        Type IObservable.RawType => typeof(T);

        void IObservable.InitRawValueWithoutCb(object val)
        {
            _value = (T)val;
        }

        public void ForceTrigger()
        {
            OnValueChanged?.Invoke(_value);
        }

        public static implicit operator T(ObservableProperty<T> property)
        {
            return property._value;
        }

        public bool IsFromPool { get; set; }
        T IObservable<T>.TValue { get => _value; set => Value = value; }

        void IPool.OnFree()
        {
            OnFree?.Invoke(this);
            OnValueChanged = null;
            OnFree = null;
            _value = default;
        }

        public void Dispose()
        {
            ObjectPool.Instance.Recycle(this);
        }

        void IObservable<T>.AddTListener(Action<T> listener)
        {
            AddListener(listener);
        }
    }
}