using System;
using System.Collections;
using System.Collections.Generic;
using Nino.Core;
using Sirenix.OdinInspector;
using UnityEngine;

namespace ET
{
    [HideReferenceObjectPicker]
    [NinoType]
    public class AchievementConfig
    {
        [ReadOnly]
        [HorizontalGroup("ID")]
        public long Id;

#if UNITY_EDITOR
        [HorizontalGroup("ID")]
        [Button("拷贝Id", ButtonSizes.Medium)]
        private void CopyId()
        {
            GUIUtility.systemCopyBuffer = this.Id.ToString();
        }
#endif

        [LabelText("组Id")]
        public string GroupId;

        [LabelText("组内索引")]
        [ReadOnly]
        public int GroupIndex;

        public AchievementItemConfig Item = new AchievementItemConfig();
    }

    [NinoType]
    public class AchievementItemConfig
    {
        public string Desc;

        [ValueDropdown("targets")]
        public IAchievementTarget Target;

        [ValueDropdown("rewardConfigs")]
        public IRewardConfig RewardConfig;

#if UNITY_EDITOR
        private ValueDropdownList<IAchievementTarget> _targets;

        private ValueDropdownList<IAchievementTarget> targets
        {
            get
            {
                if (_targets == null)
                {
                    _targets = new ValueDropdownList<IAchievementTarget>();
                    var types = this.GetType().Assembly.ExportedTypes;
                    foreach (var type in types)
                    {
                        if (typeof(IAchievementTarget).IsAssignableFrom(type) && !type.IsAbstract && type.IsClass && !type.IsGenericType)
                        {
                            var labelText = type.GetFirstAttribute<LabelTextAttribute>(false);
                            var label = labelText == null ? type.Name : labelText.Text;
                            _targets.Add(label, Activator.CreateInstance(type) as IAchievementTarget);
                        }
                    }
                }

                return _targets;
            }
        }

        private ValueDropdownList<IRewardConfig> _rewardConfigs;

        private ValueDropdownList<IRewardConfig> rewardConfigs
        {
            get
            {
                if (_rewardConfigs == null)
                {
                    _rewardConfigs = new ValueDropdownList<IRewardConfig>();
                    var types = this.GetType().Assembly.ExportedTypes;
                    foreach (var type in types)
                    {
                        if (typeof(IRewardConfig).IsAssignableFrom(type) && !type.IsAbstract && type.IsClass)
                        {
                            var labelText = type.GetFirstAttribute<LabelTextAttribute>(false);
                            var label = labelText == null ? type.Name : labelText.Text;
                            _rewardConfigs.Add(label, Activator.CreateInstance(type) as IRewardConfig);
                        }
                    }
                }

                return _rewardConfigs;
            }
        }
#endif
    }

    [HideReferenceObjectPicker]
    [NinoType]
    public interface IAchievementTarget
    {
        int Value { get; }
    }

    public interface IAchievementIntTarget : IAchievementTarget
    {
        int TargetValue { get; }
    }

    public interface IAchievementBoolTarget : IAchievementTarget
    {
        bool TargetValue { get; }
    }

    public interface IAchievementModuleDataTarget : IAchievementTarget
    {
        int ModuleDataEvent { get; }
    }

    [Serializable]
    [NinoType(includeNonPublicMembers: true)]
    public partial class AchievementModuleDataTarget<T> : IAchievementModuleDataTarget
#if UNITY_EDITOR
        , IEditorConfigSerializable
#endif
    {
        [SerializeField]
        [ReadOnly]
        protected int moduleDataEvent;

        public int ModuleDataEvent => this.moduleDataEvent;

#if UNITY_EDITOR
        [ShowInInspector]
        [NinoIgnore]
        [ValueDropdown(nameof(ModuleDataEventNames))]
        [OnValueChanged(nameof(OnModuleDataEventNameChanged))]
        private string moduleDataEventName;

        private void OnModuleDataEventNameChanged()
        {
            this.moduleDataEvent = ModuleDataEvents.EventName2Id(this.moduleDataEventName);
        }

        private ValueDropdownList<string> ModuleDataEventNames => ModuleDataEvents.GetModuleDataEventNames(typeof(T));
#endif

#if UNITY_EDITOR
        public void OnAfterDeserialize()
        {
            this.moduleDataEventName = ModuleDataEvents.Id2EventName(this.moduleDataEvent);
        }

        public void OnBeforeSerialize()
        {
        }
#endif

        public int Value
        {
            get
            {
                if (this is IAchievementIntTarget intTarget)
                    return intTarget.TargetValue;
                if (this is IAchievementBoolTarget boolTarget)
                    return 1;
                throw new Exception("未知类型");
            }
        }
    }

    [LabelText("模块数据_整数")]
    [Serializable]
    public partial class AchievementModuleDataIntTarget : AchievementModuleDataTarget<int>, IAchievementIntTarget
    {
        [SerializeField]
        private int targetValue;

        public int TargetValue => targetValue;
    }

    [LabelText("模块数据_布尔")]
    [Serializable]
    public partial class AchievementModuleDataBoolTarget : AchievementModuleDataTarget<bool>, IAchievementBoolTarget
    {
        [SerializeField]
        private bool targetValue;

        public bool TargetValue => targetValue;
    }

    [LabelText("模块数据_集合")]
    [Serializable]
    public partial class AchievementModuleDataListTarget : AchievementModuleDataTarget<ICollection>, IAchievementIntTarget
    {
        [SerializeField]
        [LabelText("目标数量")]
        [NinoMember(1)]
        private int targetValue;

        public int TargetValue => targetValue;
    }
}