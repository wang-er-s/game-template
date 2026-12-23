using System;

namespace ET
{
    public interface IYIUIDisable
    {
        void OnDisable();
    }

    /// <summary>
    /// 被隐藏时事件
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static void Disable(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIDisable iYIUIDisable)
            {
                try
                {
                    iYIUIDisable.OnDisable();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}