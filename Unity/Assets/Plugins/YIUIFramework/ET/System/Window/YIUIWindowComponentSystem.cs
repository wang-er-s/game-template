//------------------------------------------------------------
// Author: 亦亦
// Mail: 379338943@qq.com
// Data: 2023年2月12日
//------------------------------------------------------------

namespace ET
{
    /// <summary>
    /// UI窗口组件
    /// </summary>
    [FriendOf(typeof(YIUIWindowComponent))]
    [EntitySystemOf(typeof(YIUIWindowComponent))]
    public static partial class YIUIWindowComponentSystem
    {
        [EntitySystem]
        private static void Awake(this ET.YIUIWindowComponent self)
        {

        }
        [EntitySystem]
        private static void Destroy(this ET.YIUIWindowComponent self)
        {

        }
    }
}