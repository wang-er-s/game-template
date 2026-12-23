using System;

namespace ET
{
    public interface IYIUIBackClose
    {
        ETTask OnBackClose(YIUIPanelInfo addPanelInfo);
    }
    
    public static partial class YIUIEventSystem
    {
        /// <summary>
        /// 触发堆栈时
        /// 被关闭触发 (有界面打开 当前界面被关闭)
        /// 自己被关闭
        /// </summary>
        public static async ETTask BackClose(Entity component, YIUIPanelInfo addPanelInfo)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIBackClose iYIUIBackClose)
            {
                try
                {
                    await iYIUIBackClose.OnBackClose(addPanelInfo);
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}