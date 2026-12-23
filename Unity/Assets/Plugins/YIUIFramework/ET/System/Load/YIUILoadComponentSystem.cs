//------------------------------------------------------------
// Author: 亦亦
// Mail: 379338943@qq.com
// Data: 2023年2月12日
//------------------------------------------------------------

namespace ET
{
    /// <summary>
    /// UI面板组件
    /// </summary>
    [EntitySystemOf(typeof(YIUILoadComponent))]
    public static partial class YIUILoadComponentSystem
    {
        [EntitySystem]
        private static void Awake(this ET.YIUILoadComponent self)
        {

        }
        [EntitySystem]
        private static void Awake(this ET.YIUILoadComponent self, string args2)
        {

        }
        [EntitySystem]
        private static void Destroy(this ET.YIUILoadComponent self)
        {

        }
    }
}