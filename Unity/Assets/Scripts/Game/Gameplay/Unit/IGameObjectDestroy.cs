namespace ET
{
    public interface IGameObjectDestroy
    {
        /// <summary>
        /// 在销毁或者回收的时候会调用
        /// </summary>
        void OnGoDestroy();
    }
}
