using System;
using YIUIFramework;

namespace ET
{
    public partial class UIMessageTipsViewComponent : Entity, IYIUIInitialize, IYIUIOpen, IYIUIOpenTween, IYIUICloseTween, IDestroy
    {
        public MessageTipsExtraData ExtraData;

        void IYIUIInitialize.Init()
        {
        }

        async ETTask<bool> IYIUIOpen.OnOpen()
        {
            await ETTask.CompletedTask;
            return true;
        }

        async ETTask IYIUIOpenTween.OnOpenTweenStart()
        {
            await WindowFadeAnim.In(this.UIBase);
        }

        async ETTask IYIUICloseTween.OnCloseTweenStart()
        {
            await WindowFadeAnim.Out(this.UIBase);
        }

        void IDestroy.Destroy()
        {
        }

        private void OnEventConfirmAction()
        {
            this.ExtraData?.ConfirmCallBack?.Invoke();
            TipsHelper.CloseTipsViewSync(this);
        }

        private void OnEventCancelAction()
        {
            this.ExtraData?.CancelCallBack?.Invoke();
            TipsHelper.CloseTipsView(this).NoContext();
        }

        private void OnEventCloseAction()
        {
            this.ExtraData?.CloseCallBack?.Invoke();
            TipsHelper.CloseTipsView(this).NoContext();
        }
    }

    //额外参数
    [EnableClass]
    public class MessageTipsExtraData
    {
        public string ConfirmName;     //确定按钮换名字
        public Action ConfirmCallBack; //确定方法
        public string CancelName;      //取消按钮换名字
        public Action CancelCallBack;  //取消方法
        public Action CloseCallBack;   //关闭方法
    }
}
