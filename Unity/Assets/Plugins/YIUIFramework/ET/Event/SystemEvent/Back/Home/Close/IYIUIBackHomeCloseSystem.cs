using System;

namespace ET
{
    public interface IYIUIBackHomeClose
    {
        ETTask OnBackHomeClose(YIUIPanelInfo HomeClosePanelInfo);
    }
    
    public static partial class YIUIEventSystem
    {
        /// <summary>
        /// 触发堆栈时
        /// HomeClose触发 (有其他界面打开 当前界面被关闭)
        /// 自己被关闭
        /// </summary>
        public static async ETTask BackHomeClose(Entity component, YIUIPanelInfo HomeClosePanelInfo)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIBackHomeClose iYIUIBackHomeClose)
            {
                try
                {
                    await iYIUIBackHomeClose.OnBackHomeClose(HomeClosePanelInfo);
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}