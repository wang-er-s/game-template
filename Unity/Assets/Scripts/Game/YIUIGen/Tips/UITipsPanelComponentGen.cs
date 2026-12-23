using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET
{

    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [YIUI(EUICodeType.Panel, EPanelLayer.Tips)]
    [FriendOf(typeof(YIUIPanelComponent))]
    [FriendOf(typeof(YIUIWindowComponent))]
    [FriendOf(typeof(YIUIViewComponent))]
    [FriendOf(typeof(YIUIComponent))]
    public partial class UITipsPanelComponent: IAwake, IYIUIBind
    {
        public const string PkgName = "Tips";
        public const string ResName = "TipsPanel";

        private EntityRef<YIUIComponent> u_UIBase;
        public YIUIComponent UIBase => u_UIBase;
        private EntityRef<YIUIWindowComponent> u_UIWindow;
        public YIUIWindowComponent UIWindow => u_UIWindow;
        private EntityRef<YIUIPanelComponent> u_UIPanel;
        public YIUIPanelComponent UIPanel => u_UIPanel;
        private EntityRef<YIUIBindComponent> u_UIBind;
        private YIUIBindComponent UIBind => u_UIBind;


        void IAwake.Awake()
        {
        }

        void IYIUIBind.Bind()
        {
            this.AddComponent<YIUIResCacheComponent>(true);
            this.u_UIBase = this.GetParent<YIUIComponent>();
            this.u_UIWindow = this.UIBase.GetComponent<YIUIWindowComponent>();
            this.u_UIPanel = this.UIBase.GetComponent<YIUIPanelComponent>();
            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();
            this.UIWindow.WindowOption = EWindowOption.BanTween|EWindowOption.BanAwaitOpenTween|EWindowOption.BanAwaitCloseTween|EWindowOption.SkipOtherOpenTween|EWindowOption.SkipOtherCloseTween|EWindowOption.SkipHomeOpenTween|EWindowOption.AllowOptionByTween;
            this.UIPanel.Layer = EPanelLayer.Tips;
            this.UIPanel.PanelOption = EPanelOption.TimeCache;
            this.UIPanel.StackOption = EPanelStackOption.None;
            this.UIPanel.Priority = 9999;
            this.UIPanel.CachePanelTime = 10;


        }
    }
}