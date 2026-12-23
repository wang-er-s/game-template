using System;

namespace ET
{
    public interface IYIUICloseTweenEnd
    {
        void OnCloseTweenEnd();
    }
    
    /// <summary>
    /// 关闭动画结束消息
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static void CloseTweenEnd(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUICloseTweenEnd iYIUICloseTweenEnd)
            {
                try
                {
                    iYIUICloseTweenEnd.OnCloseTweenEnd();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }

}