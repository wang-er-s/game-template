using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET
{

    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [YIUI(EUICodeType.Panel, EPanelLayer.Top)]
    [FriendOf(typeof(YIUIPanelComponent))]
    [FriendOf(typeof(YIUIWindowComponent))]
    [FriendOf(typeof(YIUIViewComponent))]
    [FriendOf(typeof(YIUIComponent))]
    public partial class UILoadingPanelComponent: IAwake, IYIUIBind
    {
        public const string PkgName = "Loading";
        public const string ResName = "LoadingPanel";

        private EntityRef<YIUIComponent> u_UIBase;
        public YIUIComponent UIBase => u_UIBase;
        private EntityRef<YIUIWindowComponent> u_UIWindow;
        public YIUIWindowComponent UIWindow => u_UIWindow;
        private EntityRef<YIUIPanelComponent> u_UIPanel;
        public YIUIPanelComponent UIPanel => u_UIPanel;
        private EntityRef<YIUIBindComponent> u_UIBind;
        private YIUIBindComponent UIBind => u_UIBind;
        private YIUIFramework.CustomImage img_Bg;
        private YIUIFramework.CustomTextMeshProUGUI txt_Tips;
        private YIUIFramework.CustomImage img_RotateIcon;
        private YIUIFramework.FillSlicedImage img_Progress;
        private YIUIFramework.CustomTextMeshProUGUI txt_Progress;
        private YIUIFramework.CustomTextMeshProUGUI txt_Ver;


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
            this.UIWindow.WindowOption = EWindowOption.BanTween;
            this.UIPanel.Layer = EPanelLayer.Top;
            this.UIPanel.PanelOption = EPanelOption.TimeCache;
            this.UIPanel.StackOption = EPanelStackOption.VisibleTween;
            this.UIPanel.Priority = 0;
            this.UIPanel.CachePanelTime = 10;

            this.img_Bg = this.UIBase.ComponentTable.FindComponent<YIUIFramework.CustomImage>("img_Bg");
            this.txt_Tips = this.UIBase.ComponentTable.FindComponent<YIUIFramework.CustomTextMeshProUGUI>("txt_Tips");
            this.img_RotateIcon = this.UIBase.ComponentTable.FindComponent<YIUIFramework.CustomImage>("img_RotateIcon");
            this.img_Progress = this.UIBase.ComponentTable.FindComponent<YIUIFramework.FillSlicedImage>("img_Progress");
            this.txt_Progress = this.UIBase.ComponentTable.FindComponent<YIUIFramework.CustomTextMeshProUGUI>("txt_Progress");
            this.txt_Ver = this.UIBase.ComponentTable.FindComponent<YIUIFramework.CustomTextMeshProUGUI>("txt_Ver");

        }
    }
}