using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET
{

    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [YIUI(EUICodeType.Common)]
    public partial class UIRedDotStackItemComponent: IAwake, IYIUIBind
    {
        public const string PkgName = "RedDot";
        public const string ResName = "RedDotStackItem";

        private EntityRef<YIUIComponent> u_UIBase;
        public YIUIComponent UIBase => u_UIBase;
        private EntityRef<YIUIBindComponent> u_UIBind;
        private YIUIBindComponent UIBind => u_UIBind;
        private TMPro.TextMeshProUGUI u_ComStackText;


        void IAwake.Awake()
        {
        }

        void IYIUIBind.Bind()
        {
            this.u_UIBase = this.GetParent<YIUIComponent>();
            this.AddComponent<YIUIResCacheComponent>(true);
            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();

            this.u_ComStackText = this.UIBase.ComponentTable.FindComponent<TMPro.TextMeshProUGUI>("u_ComStackText");

        }
    }
}