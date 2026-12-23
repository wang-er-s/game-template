namespace ET
{
    /// <summary>
    /// 排行榜数据结构
    /// </summary>
    public class RankData
    {
        /// <summary>
        /// 玩家ID（0表示NPC）
        /// </summary>
        public string PlayerId;

        /// <summary>
        /// 排名
        /// </summary>
        public int Rank;

        /// <summary>
        /// 玩家名称
        /// </summary>
        public string PlayerName;

        /// <summary>
        /// 分数
        /// </summary>
        public int Score;

        /// <summary>
        /// 是否是玩家自己
        /// </summary>
        public bool IsPlayer;
    }
}

