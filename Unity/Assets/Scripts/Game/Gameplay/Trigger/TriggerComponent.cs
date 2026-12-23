using System;

namespace ET
{
    [ComponentOf(typeof(Unit))]
    public class TriggerComponent : Entity, IAwake, IDestroy
    {
        private ListComponent<(RoleCast cast, ObservableList<long> waitList)> triggerEnterList;
        private ListComponent<(RoleCast cast, ObservableList<long> waitList)> triggerStayList;
        private EntityRef<RoleCastComponent> roleCast;

        public void Awake()
        {
            this.triggerEnterList = ListComponent<(RoleCast cast, ObservableList<long> waitList)>.Create();
            this.triggerStayList = ListComponent<(RoleCast cast, ObservableList<long> waitList)>.Create();
            this.roleCast = this.GetParent<Unit>().GetComponent<RoleCastComponent>();
        }

        public void TriggerEnter(long id) => QueueTrigger(id, 0);
        public void TriggerStay(long id) => QueueTrigger(id, 1);
        public void TriggerExit(long id) => QueueTrigger(id, 2);

        private void QueueTrigger(long id, int kind)
        {
            EntityRef<TriggerComponent> reference = this;
            void Apply()
            {
                TriggerComponent current = reference;
                if (current == null || current.IsDisposed) return;
                if (kind == 0) current.ProcessEnter(id);
                else if (kind == 1) current.ProcessStay(id);
                else current.ProcessExit(id);
            }

            Apply();
        }

        private void ProcessEnter(long id)
        {
            if (this.triggerEnterList.Count <= 0) return;
            for (int i = 0; i < this.triggerEnterList.Count; i++)
            {
                var list = this.triggerEnterList[i];
                if (list.waitList == null)
                {
                    this.triggerEnterList.RemoveAt(i);
                    i--;
                }
            }

            Unit target = this.Scene().GetComponent<UnitComponent>().Get(id);
            if (target == null) return;
            if (target == null || target.IsDisposed) return;
            using var foreachList = ListComponent<(RoleCast cast, ObservableList<long> waitList)>.Create();
            foreachList.AddRange(this.triggerEnterList);
            foreach (var valueTuple in foreachList)
            {
                CheckTrigger(target, valueTuple.cast, this.roleCast, valueTuple.waitList, true);
            }
        }

        private void ProcessStay(long id)
        {
            if (this.triggerStayList.Count <= 0) return;
            for (int i = 0; i < this.triggerStayList.Count; i++)
            {
                var list = this.triggerStayList[i];
                if (list.waitList == null)
                {
                    this.triggerStayList.RemoveAt(i);
                    i--;
                }
            }

            Unit target = this.Scene().GetComponent<UnitComponent>().Get(id);
            if (target == null || target.IsDisposed) return;
            using var foreachList = ListComponent<(RoleCast cast, ObservableList<long> waitList)>.Create();
            foreachList.AddRange(this.triggerStayList);
            foreach (var valueTuple in foreachList)
            {
                CheckTrigger(target, valueTuple.cast, this.roleCast, valueTuple.waitList, true);
            }
        }

        
        private void ProcessExit(long id)
        {
            if (this.triggerStayList.Count <= 0) return;
            for (int i = 0; i < this.triggerStayList.Count; i++)
            {
                var list = this.triggerStayList[i];
                if (list.waitList == null)
                {
                    this.triggerStayList.RemoveAt(i);
                    i--;
                }
            }

            Unit target = this.Scene().GetComponent<UnitComponent>().Get(id);
            if (target == null || target.IsDisposed) return;
            using var foreachList = ListComponent<(RoleCast cast, ObservableList<long> waitList)>.Create();
            foreachList.AddRange(this.triggerStayList);
            foreach (var valueTuple in foreachList)
            {
                CheckTrigger(target, valueTuple.cast, this.roleCast, valueTuple.waitList, false);
            }
        }

        public ObservableList<long> Watch(RoleCast cast, TriggerWatchType watchType, bool cancelWatchWhenListDispose = true)
        {
            var list = ObjectPool.Instance.Fetch<ObservableList<long>>();
            if (cancelWatchWhenListDispose)
            {
                EntityRef<TriggerComponent> reference = this;
                list.AddOnFreeListener(l =>
                {
                    TriggerComponent current = reference;
                    if (current != null && !current.IsDisposed) current.CancelWatch(l, watchType);
                });
            }
        
            switch (watchType)
            {
                case TriggerWatchType.Enter:
                    this.triggerEnterList.Add((cast, list));
                    break;
                case TriggerWatchType.Stay:
                    this.triggerStayList.Add((cast, list));
                    break;
            }
            return list;
        }

        public void CancelWatch(ObservableList<long> waitList, TriggerWatchType watchType)
        {
            ListComponent<(RoleCast cast, ObservableList<long> waitList)> list = null;
            switch (watchType)
            {
                case TriggerWatchType.Enter:
                    list = this.triggerEnterList;
                    break;
                case TriggerWatchType.Stay:
                    list = this.triggerStayList;
                    break;
            }
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].waitList == waitList)
                {
                    list[i] = default;
                    break;
                }
            }
        }
        
        private static void CheckTrigger(Unit other, RoleCast roleCast, RoleCastComponent roleCastComponent, ObservableList<long> outList, bool add)
        {
            if(roleCastComponent == null) return;
            var cast = roleCastComponent.GetRoleCastToTarget(other);
            if (roleCast.HasFlag(cast))
            {
                if (add)
                {
                    outList.TryAddSingle(other.Id);
                }
                else
                {
                    outList.Remove(other.Id);
                }
            }
        }

        public void Destroy()
        {
            this.triggerEnterList.Dispose();
            this.triggerStayList.Dispose();
            this.triggerEnterList = null;
            this.triggerStayList = null;
            roleCast = default;
        }

        public enum TriggerWatchType
        {
            Enter,
            Stay,
        }
    }
}