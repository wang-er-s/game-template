using UnityEngine;

namespace ET
{
    public readonly struct UnitInitData
    {
        public readonly string Prefab;
        public readonly bool FromPool;
        public readonly Unit Parent;
        public readonly string ParentHangPoint;
        public readonly bool IsSetParentTransform;
        public readonly Transform ExistingTransform;

        public UnitInitData(string prefab, bool fromPool = true, Unit parent = null, string parentHangPoint = null, bool isSetParentTransform = true)
        {
            this.Prefab = prefab;
            this.FromPool = fromPool;
            this.Parent = parent;
            this.ParentHangPoint = parentHangPoint;
            this.IsSetParentTransform = isSetParentTransform;
            this.ExistingTransform = null;
        }

        public UnitInitData(Transform existingTransform)
        {
            this.Prefab = null;
            this.FromPool = false;
            this.Parent = null;
            this.ParentHangPoint = null;
            this.IsSetParentTransform = false;
            this.ExistingTransform = existingTransform;
        }
    }
}
