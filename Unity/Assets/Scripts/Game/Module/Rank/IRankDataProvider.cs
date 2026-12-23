namespace ET
{
    /// <summary>
    /// 排行榜数据提供者接口
    /// 支持多种数据源实现：假数据、服务器数据等
    /// </summary>
    public interface IRankDataProvider
    {
        /// <summary>
        /// 初始化数据源
        /// </summary>
        /// <returns>异步任务</returns>
        ETTask Initialize();

        /// <summary>
        /// 获取指定排名的数据
        /// </summary>
        /// <param name="rank">排名（从1开始）</param>
        /// <returns>排行榜数据，如果排名无效返回null</returns>
        RankData GetRankData(int rank);

        /// <summary>
        /// 获取排行榜数据列表（分页）
        /// </summary>
        /// <param name="startRank">起始排名（从1开始）</param>
        /// <param name="count">获取数量</param>
        /// <returns>排行榜数据列表</returns>
        ListComponent<RankData> GetRankList(int startRank, int count);

        /// <summary>
        /// 计算玩家排名
        /// </summary>
        /// <param name="playerId">玩家ID</param>
        /// <param name="score">玩家分数</param>
        /// <returns>玩家排名（从1开始）</returns>
        int CalculatePlayerRank(string playerId, int score);
    }
}

