using System.Collections.Generic;
using Nino.Core;
using Sirenix.OdinInspector;
using UnityEngine;

namespace ET
{
    [NinoType]
    public class TaskConfig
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

        public TimeWheelCycle RefreshCycle;

        public AchievementItemConfig Config;
    }
}