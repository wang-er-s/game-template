namespace ET
{
    public enum GameModuleSortEnum
    {
        /// <summary>
        ///     PlayerModule 早于任何Module
        /// </summary>
        Player,
        UnLock1,
        UnLock2,
        UnLock3,
        UnLock4,
        /// <summary>
        ///  默认没有解锁的，需要等待条件解锁的
        /// </summary>
        DefaultLockSort
    }
}