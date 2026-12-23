using System;

namespace ET
{
    public interface IYIUIBackHomeOpen
    {
        ETTask OnBackHomeOpen();
    }

    public static partial class YIUIEventSystem
    {
        /// <summary>
        /// 触发堆栈时
        /// HomeOpen触发 (当前界面home打开 其他全部关闭)
        /// 自己被打开
        /// </summary>
        public static async ETTask BackHomeOpen(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIBackHomeOpen iYIUIBackHomeOpen)
            {
                try
                {
                    await iYIUIBackHomeOpen.OnBackHomeOpen();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}