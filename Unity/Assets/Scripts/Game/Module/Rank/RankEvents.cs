namespace ET
{
    /// <summary>
    /// 排行榜数据刷新事件
    /// </summary>
    public struct RankDataChangedEvent
    {

    }
    
    /// <summary>
    /// 玩家排名变化事件
    /// </summary>
    public struct PlayerRankChangedEvent
    {
        /// <summary>
        /// 旧排名
        /// </summary>
        public int OldRank;
        
        /// <summary>
        /// 新排名
        /// </summary>
        public int NewRank;
        
        /// <summary>
        /// 当前分数
        /// </summary>
        public int Score;
    }
    
    /// <summary>
    /// 排行榜奖励领取事件
    /// </summary>
    public struct RankRewardReceivedEvent
    {
        /// <summary>
        /// 领取奖励时的排名
        /// </summary>
        public int RewardRank;
        
        /// <summary>
        /// 奖励内容描述
        /// </summary>
        public string RewardDesc;
    }
}

