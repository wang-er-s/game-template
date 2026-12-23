using YIUIFramework;

namespace ET
{
    public partial class UIRedDotStackItemComponent : Entity, IYIUIInitialize, IDestroy
    {
        public RedDotStack RedDotStackData;

        void IYIUIInitialize.Init()
        {
        }

        void IDestroy.Destroy()
        {
        }

        public void RefreshData(RedDotStack data)
        {
            this.RedDotStackData = data;
        }

        private void OnEventShowStackAction()
        {
            this.u_ComStackText.text = this.RedDotStackData?.GetStackContent() ?? "";
        }
    }
}
