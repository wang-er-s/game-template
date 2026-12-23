using YIUIFramework;

namespace ET
{
    public partial class UITextTipsViewComponent : Entity, IYIUIInitialize, IYIUIOpen, IYIUIOpenTween, IDestroy
    {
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
            await ETTask.CompletedTask;
        }

        void IDestroy.Destroy()
        {
        }

        private async ETTask PlayAnimation()
        {
            EntityRef<UITextTipsViewComponent> selfRef = this;
            this.u_ComAnimation.Play(this.u_ComAnimation.clip.name);
            await this.Root().GetComponent<TimerComponent>().WaitAsync((long)(this.u_ComAnimation.clip.length * 1000));
            UITextTipsViewComponent self = selfRef;
            if (self == null || self.IsDisposed)
            {
                return;
            }
            await TipsHelper.CloseTipsView(self);
        }
    }
}
