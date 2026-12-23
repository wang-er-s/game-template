//------------------------------------------------------------
// Author: 亦亦
// Mail: 379338943@qq.com
// Data: 2023年2月12日
//------------------------------------------------------------

using YIUIFramework;

namespace ET
{
    [FriendOf(typeof(YIUIMgrComponent))]
    [EntitySystemOf(typeof(YIUIMgrComponent))]
    public static partial class YIUIMgrComponentSystem
    {
        [EntitySystem]
        public static void Awake(this YIUIMgrComponent self)
        {
            YIUIMgrComponent.m_InstRef = self;
            self.AddComponent<YIUIEventComponent>();
            self.AddComponent<YIUILoadComponent>();
            self.BindInit  = YIUIBindHelper.InitAllBind();
            self.m_RootRef = self.Root().AddComponent<YIUIRootComponent>();
        }

        [EntitySystem]
        public static void Destroy(this YIUIMgrComponent self)
        {
            YIUIMgrComponent.m_InstRef = null;
            ET.Root.Instance?.Scene?.RemoveComponent<YIUIRootComponent>();
            YIUILoadHelper.ReleaseAll();
            YIUIBindHelper.Reset();
            SingletonMgr.Dispose();
            self.ResetRoot();
        }
    }
}