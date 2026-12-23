namespace ET
{
    /// <summary>
    /// 排行榜数据提供者类型。
    /// </summary>
    public enum RankProviderType
    {
        /// <summary>
        /// 假数据（本地模拟）
        /// </summary>
        Fake = 0,

        /// <summary>
        /// 服务器数据（真实排行榜）
        /// </summary>
        Server = 1,
    }
}
