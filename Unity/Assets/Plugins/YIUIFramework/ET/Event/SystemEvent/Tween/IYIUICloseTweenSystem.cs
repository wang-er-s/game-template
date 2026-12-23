using System;

namespace ET
{
    public interface IYIUICloseTween
    {
        ETTask OnCloseTweenStart();
    }

    /// <summary>
    /// 关闭动画消息
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static async ETTask<bool> CloseTween(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUICloseTween iYIUICloseTween)
            {
                try
                {
                    await iYIUICloseTween.OnCloseTweenStart();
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