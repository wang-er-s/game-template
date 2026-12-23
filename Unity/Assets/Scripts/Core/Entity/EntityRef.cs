using System;

#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif

namespace ET
{
    public struct EntityRef<T> where T : Entity
    {
        private long instanceId;

        // 使用WeakReference，这样不会导致entity dispose了却无法gc的问题
        // 不过暂时没有测试WeakReference的性能
        private readonly WeakReference<T> weakRef;

        private EntityRef(T t)
        {
            if (t == null)
            {
                this.instanceId = 0;
                this.weakRef = null;
                return;
            }

            this.instanceId = t.InstanceId;
            this.weakRef = new WeakReference<T>(t);
        }

        private T UnWrap
        {
            get
            {
                if (this.instanceId == 0)
                {
                    return null;
                }

                if (!this.weakRef.TryGetTarget(out T entity))
                {
                    this.instanceId = 0;
                    return null;
                }

                if (entity.InstanceId != this.instanceId)
                {
                    this.instanceId = 0;
                    return null;
                }

                return entity;
            }
        }

        public static implicit operator EntityRef<T>(T t)
        {
            return new EntityRef<T>(t);
        }

        public static implicit operator T(EntityRef<T> v)
        {
            return v.UnWrap;
        }

        public override int GetHashCode()
        {
            T unit = UnWrap;
            if (unit == null)
            {
                return this.instanceId.GetHashCode();
            }

            return unit.GetHashCode();
        }

        public override bool Equals(object obj)
        {
            return obj is EntityRef<T> other && Equals(other);
        }

        public bool Equals(EntityRef<T> other)
        {
            return this.instanceId == other.instanceId;
        }

#if UNITY_EDITOR && ODIN_INSPECTOR
        [ShowInInspector, ReadOnly, LabelText("Target Entity")]
        private T DebugEntity => UnWrap;

        [Button("Select Entity"), ShowIf("@DebugEntity != null")]
        private void SelectEntityInHierarchy()
        {
            var target = DebugEntity;
            if (target != null && target.ViewGO != null)
            {
                UnityEditor.Selection.activeGameObject = target.ViewGO;
            }
            else
            {
                Log.Warning("[EntityWeakRef] 无法选中，ViewGO 为空");
            }
        }
#endif
    }
}