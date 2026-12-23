using YIUIFramework;

namespace ET
{
    public partial class UIRedDotDataItemComponent : Entity, IYIUIInitialize, IDestroy
    {
        public RedDotData m_Data;

        void IYIUIInitialize.Init()
        {
        }

        void IDestroy.Destroy()
        {
        }

        public void RefreshData(RedDotData data)
        {
            this.m_Data = data;
        }

        private void OnEventTipsAction(bool p1)
        {
            RedDotMgr.Inst.SetTips(this.m_Data.Key, p1);
        }

        private void OnEventParentAction()
        {
            this.Scene().UIEvent(new OnClickParentListEvent() { Data = this.m_Data }).NoContext();
        }

        private void OnEventClickItemAction()
        {
            this.Scene().UIEvent(new OnClickItemEvent { Data = this.m_Data }).NoContext();
        }

        private void OnEventChildAction()
        {
            this.Scene().UIEvent(new OnClickChildListEvent { Data = this.m_Data }).NoContext();
        }
    }
}
