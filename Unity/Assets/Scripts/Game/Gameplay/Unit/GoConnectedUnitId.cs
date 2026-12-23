using Sirenix.OdinInspector;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace ET
{
    public class GoConnectedUnitId : MonoBehaviour
    {
        [ShowInInspector]
        public long UnitId { get; private set; }

        public void SetUnitId(long unitId)
        {
            UnitId = unitId;
        }

#if UNITY_EDITOR && ENABLE_VIEW
        [Button(ButtonSizes.Large)]
        public void SelectUnit()
        {
            var unit = Root.Instance?.Scene?.CurrentScene()?.GetComponent<UnitComponent>()?.Get(UnitId);
            if (unit == null) return;
            Selection.activeGameObject = unit.ViewGO;
        }
#endif
    }
}