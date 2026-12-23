//------------------------------------------------------------
// Author: 亦亦
// Mail: 379338943@qq.com
// Data: 2023年2月12日
//------------------------------------------------------------

namespace ET
{
    /// <summary>
    /// UI面板组件
    /// </summary>
    [FriendOf(typeof(YIUIPanelComponent))]
    [EntitySystemOf(typeof(YIUIPanelComponent))]
    public static partial class YIUIPanelComponentSystem
    {
        [EntitySystem]
        public static void YIUIInitialize(this YIUIPanelComponent self)
        {
            self.InitPanelViewData();
        }

        [EntitySystem]
        public static void Destroy(this YIUIPanelComponent self)
        {
            self.StopCountDownDestroyPanel();
            string panelName = self.UIBase?.UIBindVo.ComponentType?.Name;
            if (!string.IsNullOrEmpty(panelName))
            {
                YIUIMgrComponent.Inst?.DestroyPanel(panelName);
            }
        }
        
        [EntitySystem]
        private static void Awake(this ET.YIUIPanelComponent self)
        {

        }
    }
}