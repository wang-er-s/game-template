#if ENABLE_VIEW && UNITY_EDITOR
using System.Reflection;
using Sirenix.OdinInspector;
using UnityEngine;

namespace ET
{
    public class ComponentView : MonoBehaviour
    {
#if ODIN_INSPECTOR
        // 你的 Entity 对象
        [HideInInspector]
#endif
        public Entity Component
        {
            get;
            set;
        }
#if ODIN_INSPECTOR
        [StaticField]
        private static readonly PropertyInfo instanceIdProp =
                typeof(Entity).GetProperty(nameof(Entity.InstanceId), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        [StaticField]
        private static readonly PropertyInfo idProp =
                typeof(Entity).GetProperty(nameof(Entity.Id), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        // Base Info 折叠组
        [BoxGroup("Base Info"), ShowInInspector, ReadOnly, LabelText("Instance Id")]
        public long InstanceId => Component != null ? (long)instanceIdProp.GetValue(Component) : 0;

        [BoxGroup("Base Info"), Button(ButtonSizes.Small), GUIColor(0.7f, 0.9f, 1f)]
        private void CopyInstanceId()
        {
            if (Component != null)
            {
                GUIUtility.systemCopyBuffer = InstanceId.ToString();
                Debug.Log($"[ComponentView] 已复制 InstanceId: {InstanceId}");
            }
        }

        [BoxGroup("Base Info"), ShowInInspector, ReadOnly, LabelText("Entity Id")]
        public long Id => Component != null ? (long)idProp.GetValue(Component) : 0;

        [BoxGroup("Base Info"), Button(ButtonSizes.Small), GUIColor(0.7f, 0.9f, 1f)]
        private void CopyEntityId()
        {
            if (Component != null)
            {
                GUIUtility.systemCopyBuffer = Id.ToString();
                Debug.Log($"[ComponentView] 已复制 EntityId: {Id}");
            }
        }

        // Entity Data 折叠组（可编辑）
        [BoxGroup("Entity Data"), ShowInInspector, InlineProperty, HideLabel]
        [PropertyOrder(100)]
        private Entity EditableEntityData
        {
            get => Component;
            set => Component = value;
        }
#endif
    }
}
#endif