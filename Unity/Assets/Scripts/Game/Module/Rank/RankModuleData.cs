namespace ET
{
    /// <summary>
    /// 排行榜模块数据
    /// </summary>
    [SaveDocument(GameModuleEnum.Rank, 3)]
    public class RankModuleData
    {
        /// <summary>
        /// 数据提供者类型
        /// </summary>
        [NoEventModuleData]
        [SaveField(1)]
        public RankProviderType ProviderType = RankProviderType.Fake;

        [NoEventModuleData]
        [SaveField(2)]
        public int BestRank;

        /// <summary>
        /// 已领取奖励的排名
        /// </summary>
        [NoEventModuleData]
        [SaveField(3)]
        public int HasRewardRank = 1000;
    }
}
