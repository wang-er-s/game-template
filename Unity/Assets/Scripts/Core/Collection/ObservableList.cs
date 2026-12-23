using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;

namespace ET
{
    public class ObservableList<T> : IList<T>, IReadOnlyList<T>, IObservable<List<T>>, IList, IPool, IDisposable
    {
        private event Action<NotifyCollectionChangedAction, T, int> CollectionChanged;

        private List<T> _items;
        private event Action<List<T>> ListUpdateChanged;
        private event Action<ObservableList<T>> OnFree;
        private event Action DataChanged;

        public void CopyTo(Array array, int index)
        {
            ((IList)_items).CopyTo(array, index);
        }

        public int Count => _items.Count;
        public bool IsSynchronized => ((IList)_items).IsSynchronized;
        public object SyncRoot => ((IList)_items).SyncRoot;
        public bool IsReadOnly => false;

        public ObservableList()
        {
            _items = new List<T>();
        }

        object IList.this[int index]
        {
            get => _items[index];
            set
            {
                var oldValue = _items[index];
                _items[index] = (T)value;
                if (!EqualityComparer<T>.Default.Equals(oldValue, _items[index]))
                    DataChanged?.Invoke();
            }
        }

        public static ObservableList<T> Create(IEnumerable<T> collection)
        {
            if (collection == null)
                throw new ArgumentException();
            var list = ObjectPool.Instance.Fetch<ObservableList<T>>();
            list._items.AddRange(collection);
            return list;
        }

        public static ObservableList<T> Create(T item)
        {
            var list = ObjectPool.Instance.Fetch<ObservableList<T>>();
            list._items.Add(item);
            return list;
        }

        public static ObservableList<T> Create(T item, T item2)
        {
            var list = ObjectPool.Instance.Fetch<ObservableList<T>>();
            list._items.Add(item);
            list._items.Add(item2);
            return list;
        }

        public static ObservableList<T> Create()
        {
            return ObjectPool.Instance.Fetch<ObservableList<T>>();
        }

        public IEnumerator<T> GetEnumerator()
        {
            return _items.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public void Add(T item)
        {
            if (IsReadOnly)
                throw new NotSupportedException("ReadOnlyCollection");
            AddItem(item);
        }

        public void AddRange(IEnumerable<T> items)
        {
            foreach (var item in items)
            {
                Add(item);
            }
        }

        public int Add(object value)
        {
            Add((T)value);
            return Count - 1;
        }

        public void Clear()
        {
            if (IsReadOnly)
                throw new NotSupportedException("ReadOnlyCollection");
            ClearItems();
        }

        public bool IsFromPool { get; set; }

        void IPool.OnFree()
        {
            OnFree?.Invoke(this);
            OnFree = null;
            _items.Clear();
            ClearListener();
        }

        public bool Contains(object value)
        {
            return Contains((T)value);
        }

        public int IndexOf(object value)
        {
            return IndexOf((T)value);
        }

        public void Insert(int index, object value)
        {
            Insert(index, (T)value);
        }

        public void Remove(object value)
        {
            if (value is T item)
            {
                Remove(item);
            }
            else if (value == null && default(T) == null)
            {
                Remove(default(T));
            }
        }

        public bool Contains(T item)
        {
            return _items.Contains(item);
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            if (IsReadOnly)
                throw new NotSupportedException("ReadOnlyCollection");
            _items.CopyTo(array, arrayIndex);
        }

        public bool Remove(T item)
        {
            if (IsReadOnly)
                throw new NotSupportedException("ReadOnlyCollection");
            int index = IndexOf(item);
            if (index < 0)
                return false;
            RemoveItem(index);
            return true;
        }

        public int IndexOf(T item)
        {
            return _items.IndexOf(item);
        }

        public void Insert(int index, T item)
        {
            if (IsReadOnly)
                throw new NotSupportedException("ReadOnlyCollection");
            InsertItem(index, item);
        }

        public void RemoveAt(int index)
        {
            if (IsReadOnly)
                throw new NotSupportedException("ReadOnlyCollection");
            RemoveItem(index);
        }

        public bool IsFixedSize => ((IList)_items).IsFixedSize;

        public T this[int index]
        {
            get => _items[index];
            set
            {
                if (IsReadOnly)
                    throw new NotSupportedException("ReadOnlyCollection");
                SetItem(index, value);
            }
        }

        private void AddItem(T item)
        {
            _items.Add(item);
            try
            {
                OnCollectionChanged(NotifyCollectionChangedAction.Add, item, Count - 1);
            }
            finally
            {
                DataChanged?.Invoke();
            }
        }

        private void RemoveItem(int index)
        {
            var item = _items[index];
            _items.RemoveAt(index);
            try
            {
                OnCollectionChanged(NotifyCollectionChangedAction.Remove, item, index);
            }
            finally
            {
                DataChanged?.Invoke();
            }
        }

        private void RemoveItem(T item)
        {
            var index = _items.IndexOf(item);
            if (index < 0)
                return;
            RemoveItem(index);
        }

        private void InsertItem(int index, T item)
        {
            _items.Insert(index, item);
            try
            {
                OnCollectionChanged(NotifyCollectionChangedAction.Add, item, index);
            }
            finally
            {
                DataChanged?.Invoke();
            }
        }

        private void ClearItems()
        {
            var count = Count;
            _items.Clear();
            try
            {
                OnCollectionChanged(NotifyCollectionChangedAction.Reset, default, count);
            }
            finally
            {
                if (count > 0)
                    DataChanged?.Invoke();
            }
        }

        protected void SetItem(int index, T item)
        {
            var oldValue = _items[index];
            _items[index] = item;
            bool changed = !EqualityComparer<T>.Default.Equals(oldValue, item);
            try
            {
                OnCollectionChanged(NotifyCollectionChangedAction.Replace, item, index);
            }
            finally
            {
                if (changed)
                    DataChanged?.Invoke();
            }
        }

        public void Sort()
        {
            Sort(0, Count, null);
        }

        public void Sort(IComparer<T> comparer)
        {
            Sort(0, Count, comparer);
        }

        public void Sort(int index, int count, IComparer<T> comparer)
        {
            var before = _items.ToArray();
            _items.Sort(index, count, comparer);
            NotifyDataChangedIfOrderChanged(before);
        }

        public void Sort(Comparison<T> comparison)
        {
            var before = _items.ToArray();
            _items.Sort(comparison);
            NotifyDataChangedIfOrderChanged(before);
        }

        private void NotifyDataChangedIfOrderChanged(T[] before)
        {
            for (int i = 0; i < before.Length; i++)
            {
                if (!EqualityComparer<T>.Default.Equals(before[i], _items[i]))
                {
                    DataChanged?.Invoke();
                    return;
                }
            }
        }

        public UnRegister AddOnFreeListener(Action<ObservableList<T>> listener)
        {
            OnFree += listener;
            return new UnRegister(() => OnFree -= listener);
        }

        public UnRegister AddDataChangedListener(Action listener)
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener));
            DataChanged += listener;
            return new UnRegister(() => DataChanged -= listener);
        }

        public void RemoveOnFreeListener(Action<ObservableList<T>> listener)
        {
            OnFree -= listener;
        }

        public UnRegister AddListener(Action<NotifyCollectionChangedAction, T, int> listener)
        {
            CollectionChanged += listener;
            for (int i = 0; i < Count; i++)
            {
                listener(NotifyCollectionChangedAction.Add, this[i], i);
            }

            return new UnRegister(() => RemoveListener(listener));
        }

        public UnRegister AddListenerWithoutCall(Action<NotifyCollectionChangedAction, T, int> listener)
        {
            CollectionChanged += listener;
            return new UnRegister(() => RemoveListener(listener));
        }

        public void RemoveListener(Action<NotifyCollectionChangedAction, T, int> listener)
        {
            if (CollectionChanged != null) CollectionChanged -= listener;
        }

        public void RemoveListener(Action<List<T>> listener)
        {
            ListUpdateChanged -= listener;
        }

        public UnRegister AddListener(Action<List<T>> listener)
        {
            listener(_items);
            ListUpdateChanged += listener;
            return new UnRegister(() => ListUpdateChanged -= listener);
        }

        public UnRegister AddListenerWithoutCall(Action<List<T>> listener)
        {
            ListUpdateChanged += listener;
            return new UnRegister(() => ListUpdateChanged -= listener);
        }

        private void OnCollectionChanged(NotifyCollectionChangedAction type, T item, int index)
        {
            CollectionChanged?.Invoke(type, item, index);
            ListUpdateChanged?.Invoke(this);
        }

        public void ClearListener()
        {
            ListUpdateChanged = null;
            CollectionChanged = null;
            DataChanged = null;
        }

        public static implicit operator List<T>(ObservableList<T> self)
        {
            return self._items;
        }

        void IObservable.AddRawListener(Action<object> listener)
        {
            ListUpdateChanged += (l) => listener(l);
        }

        object IObservable.RawValue => _items;
        Type IObservable.RawType => _items.GetType();

        List<T> IObservable<List<T>>.TValue
        {
            get => _items;
            set
            {
                if (value == null)
                {
                    Log.Error($"{nameof(ObservableList<T>)} init value can not be null");
                }

                _items = value;
            }
        }

        void IObservable.InitRawValueWithoutCb(object val)
        {
            if (val == null)
            {
                Log.Error($"{nameof(ObservableList<T>)} init value can not be null");
            }

            _items = (List<T>)val;
        }

        void IObservable.ForceTrigger()
        {
            ListUpdateChanged?.Invoke(_items);
            CollectionChanged?.Invoke(NotifyCollectionChangedAction.Move, default, 0);
        }

        public void Dispose()
        {
            ObjectPool.Instance.Recycle(this);
        }

        void IObservable<List<T>>.AddTListener(Action<List<T>> listener)
        {
            AddListener(listener);
        }
    }
}