using ET;

namespace YIUIFramework
{
    public abstract class BaseBind :  IPool
    {

        public bool IsFromPool { get; set; }

        /// <summary>
        /// 销毁的时候
        /// </summary>
        void IPool.OnFree()
        {
            this.Free();
        }
        protected abstract void Free();
    }
    
    public enum BindType
    {
        OnWay,
        Revert
    }
}