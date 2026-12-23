using System;

namespace ET
{
    public interface IYIUIOpenTweenEnd
    {
        void OnOpenTweenEnd();
    }

    /// <summary>
    /// 打开动画结束消息
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static void OpenTweenEnd(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIOpenTweenEnd iYIUIOpenTweenEnd)
            {
                try
                {
                    iYIUIOpenTweenEnd.OnOpenTweenEnd();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}