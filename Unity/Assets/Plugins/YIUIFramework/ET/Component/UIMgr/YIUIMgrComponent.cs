//------------------------------------------------------------
// Author: 亦亦
// Mail: 379338943@qq.com
// Data: 2023年2月12日
//------------------------------------------------------------

namespace ET
{
    /// <summary>
    /// 全局唯一的UI管理器
    /// </summary>
    [ComponentOf(typeof (Scene))]
    public partial class YIUIMgrComponent: Entity, IAwake, IDestroy
    {
        internal static EntityRef<YIUIMgrComponent>  m_InstRef;
        public static   YIUIMgrComponent             Inst => m_InstRef;
        internal        EntityRef<YIUIRootComponent> m_RootRef;
        public          YIUIRootComponent            Root => m_RootRef;

        void IAwake.Awake()
        {
            this.Awake();
        }

        void IDestroy.Destroy()
        {
            this.Destroy();
        }

        internal bool IsTeardown()
        {
            Scene rootScene = ET.Root.Instance?.Scene;
            return this.IsDisposed || rootScene == null || rootScene.IsDisposed || this.Root == null || this.Root.IsDisposed;
        }

        internal void TryPublishEvent<T>(T evt) where T : struct
        {
            if (this.IsTeardown() || EventSystem.Instance == null)
            {
                return;
            }

            EventSystem.Instance.Publish(ET.Root.Instance.Scene, evt);
        }
    }
}