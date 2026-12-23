//------------------------------------------------------------
// Author: 亦亦
// Mail: 379338943@qq.com
// Data: 2023年2月12日
//------------------------------------------------------------

namespace ET
{
    [FriendOf(typeof (YIUIRootComponent))]
    [EntitySystemOf(typeof(YIUIRootComponent))]
    public static partial class YIUIRootComponentSystem
    {
        [EntitySystem]
        public static void Awake(this YIUIRootComponent self)
        {

        }
    }
}