using System;

namespace ET
{
    public interface IYIUIBind
    {
        void Bind();
    }

    /// <summary>
    /// 绑定事件 也可以理解为UI的初始化前
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static void Bind(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return;
            }

            if (component is IYIUIBind iYIUIBind)
            {
                try
                {
                    iYIUIBind.Bind();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }
        }
    }
}