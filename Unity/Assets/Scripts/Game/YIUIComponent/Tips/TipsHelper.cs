using YIUIFramework;

namespace ET
{
    /// <summary>
    /// 弹窗助手
    /// 可打开任意View
    /// View关闭发送回收消息 EventPutTipsView
    /// </summary>
    public static class TipsHelper
    {
        //关闭某个Tips通用方法
        public static async ETTask CloseTipsView(Entity view, bool tween = true)
        {
            await view.Scene().UIEvent(new EventPutTipsView() { View = view, Tween = tween });
        }

        //同步方法 只是为了少写个Coroutine好看
        public static void CloseTipsViewSync(Entity view, bool tween = true)
        {
            CloseTipsView(view, tween).NoContext();
        }
    }
}
