using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET
{

    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [YIUI(EUICodeType.View)]
    [FriendOf(typeof(YIUIPanelComponent))]
    [FriendOf(typeof(YIUIWindowComponent))]
    [FriendOf(typeof(YIUIViewComponent))]
    [FriendOf(typeof(YIUIComponent))]
    public partial class UITextTipsViewComponent: IAwake, IYIUIBind
    {
        public const string PkgName = "Tips";
        public const string ResName = "TextTipsView";

        private EntityRef<YIUIComponent> u_UIBase;
        public YIUIComponent UIBase => u_UIBase;
        private EntityRef<YIUIWindowComponent> u_UIWindow;
        public YIUIWindowComponent UIWindow => u_UIWindow;
        private EntityRef<YIUIViewComponent> u_UIView;
        private YIUIViewComponent UIView => u_UIView;
        private EntityRef<YIUIBindComponent> u_UIBind;
        private YIUIBindComponent UIBind => u_UIBind;
        private UnityEngine.RectTransform u_ComContent;
        private UnityEngine.Animation u_ComAnimation;


        void IAwake.Awake()
        {
        }

        void IYIUIBind.Bind()
        {
            this.AddComponent<YIUIResCacheComponent>(true);
            this.u_UIBase = this.GetParent<YIUIComponent>();
            this.u_UIWindow = this.UIBase.GetComponent<YIUIWindowComponent>();
            this.u_UIView = this.UIBase.GetComponent<YIUIViewComponent>();
            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();
            this.UIWindow.WindowOption = EWindowOption.BanTween|EWindowOption.BanAwaitOpenTween|EWindowOption.BanAwaitCloseTween|EWindowOption.SkipOtherOpenTween|EWindowOption.SkipOtherCloseTween;
            this.UIView.ViewWindowType = EViewWindowType.Popup;
            this.UIView.StackOption = EViewStackOption.VisibleTween;

            this.u_ComContent = this.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComContent");
            this.u_ComAnimation = this.UIBase.ComponentTable.FindComponent<UnityEngine.Animation>("u_ComAnimation");

        }
    }
}