using System;

namespace ET
{
    public interface IYIUIOpenTween
    {
        ETTask OnOpenTweenStart();
    }

    /// <summary>
    /// 打开动画消息
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static async ETTask<bool> OpenTween(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpenTween iYIUIOpenTween)
            {
                try
                {
                    await iYIUIOpenTween.OnOpenTweenStart();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }

            return true;
        }
    }
}