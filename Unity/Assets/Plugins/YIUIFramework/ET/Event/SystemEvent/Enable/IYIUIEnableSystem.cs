using System;

namespace ET
{
    public interface IYIUIEnable
    {
        void OnEnable();
    }

    /// <summary>
    /// 激活可用事件
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static void Enable(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIEnable iYIUIEnable)
            {
                try
                {
                    iYIUIEnable.OnEnable();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }

}