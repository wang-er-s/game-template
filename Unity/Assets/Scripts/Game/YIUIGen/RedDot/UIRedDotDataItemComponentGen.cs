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
    public partial class UIRedDotDataItemComponent: IAwake, IYIUIBind
    {
        public const string PkgName = "RedDot";
        public const string ResName = "RedDotDataItem";

        private EntityRef<YIUIComponent> u_UIBase;
        public YIUIComponent UIBase => u_UIBase;
        private EntityRef<YIUIBindComponent> u_UIBind;
        private YIUIBindComponent UIBind => u_UIBind;


        void IAwake.Awake()
        {
        }

        void IYIUIBind.Bind()
        {
            this.u_UIBase = this.GetParent<YIUIComponent>();
            this.AddComponent<YIUIResCacheComponent>(true);
            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();


        }
    }
}