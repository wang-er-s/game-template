using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 打开事件 如果没有则算成功
    /// UI的可扩展方法 可以没有
    /// 最高支持5个泛型参数
    /// 打开失败则会关闭UI
    /// ET 中的Awake 只是UI被创建 并没有被初始化
    /// 实际逻辑应该写在 Open 之后
    /// Awake 与 Open 有时序区别 与参数区别
    /// </summary>
    public static partial class YIUIEventSystem
    {
        public static async ETTask<bool> Open(Entity component)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpen open)
            {
                try
                {
                    return await open.OnOpen();
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }

            return true;
        }

        public static async ETTask<bool> Open<P1>(Entity component, P1 p1)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpen<P1> open)
            {
                try
                {
                    return await open.OnOpen(p1);
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }

            return true;
        }

        public static async ETTask<bool> Open<P1, P2>(Entity component, P1 p1, P2 p2)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpen<P1, P2> open)
            {
                try
                {
                    return await open.OnOpen(p1, p2);
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }

            return true;
        }

        public static async ETTask<bool> Open<P1, P2, P3>(Entity component, P1 p1, P2 p2, P3 p3)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpen<P1, P2, P3> open)
            {
                try
                {
                    return await open.OnOpen(p1, p2, p3);
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }

            return true;
        }

        public static async ETTask<bool> Open<P1, P2, P3, P4>(Entity component, P1 p1, P2 p2, P3 p3, P4 p4)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpen<P1, P2, P3, P4> open)
            {
                try
                {
                    return await open.OnOpen(p1, p2, p3, p4);
                }
                catch (Exception e)
                {
                    Log.Error(e.ToString());
                }
            }

            return true;
        }

        public static async ETTask<bool> Open<P1, P2, P3, P4, P5>(Entity component, P1 p1, P2 p2, P3 p3, P4 p4, P5 p5)
        {
            if (component == null || component.IsDisposed)
            {
                return true;
            }

            if (component is IYIUIOpen<P1, P2, P3, P4, P5> open)
            {
                try
                {
                    return await open.OnOpen(p1, p2, p3, p4, p5);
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