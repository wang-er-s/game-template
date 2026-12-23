using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 假排行榜数据提供者（本地模拟）
    /// </summary>
    public class FakeRankDataProvider : IRankDataProvider
    {
        /// <summary>
        /// 预生成的假分数列表（降序排列）
        /// </summary>
        private List<int> scores;

        /// <summary>
        /// 排名数据缓存
        /// </summary>
        private Dictionary<int, RankData> rankCache;

        public FakeRankDataProvider()
        {
            this.scores = new List<int>();
            this.rankCache = new Dictionary<int, RankData>();
        }

        public async ETTask Initialize()
        {
            const int baseScore = 50;
            // 生成1000条假分数数据
            for (int i = 1; i <= RankModule.MaxRank; i++)
            {
                float randomFactor = RandomGenerator.RandomNumber(1f, 1.2f);
                scores.Add((int)(baseScore * (RankModule.MaxRank - i) * randomFactor));
            }

            // 降序排列
            scores.Sort((a, b) => b.CompareTo(a));
            await ETTask.CompletedTask;
        }

        public RankData GetRankData(int rank)
        {
            if (rank < 1 || rank > RankModule.MaxRank)
            {
                Log.Error($"排名超出范围: {rank}，有效范围 [1, {RankModule.MaxRank}]");
                return null;
            }

            // 检查缓存
            if (rankCache.TryGetValue(rank, out var cached))
            {
                return cached;
            }

            // 创建新的排名数据
            var data = new RankData
            {
                PlayerId = "0", // 0表示NPC
                Rank = rank,
                PlayerName = NpcNameConfigFactory.Instance.GetRankNameByRank(rank),
                Score = scores[rank - 1], // rank从1开始，数组从0开始
                IsPlayer = false,
            };

            // 缓存
            rankCache[rank] = data;
            return data;
        }

        public ListComponent<RankData> GetRankList(int startRank, int count)
        {
            var result = ListComponent<RankData>.Create();

            int endRank = startRank + count - 1;
            if (endRank > RankModule.MaxRank)
            {
                endRank = RankModule.MaxRank;
            }

            for (int rank = startRank; rank <= endRank; rank++)
            {
                result.Add(GetRankData(rank));
            }

            return result;
        }

        public int CalculatePlayerRank(string playerId, int score)
        {
            // 使用二分查找算法计算排名
            return RankAlgorithm.BinarySearchRank(scores, score);
        }

        /// <summary>
        /// 获取指定排名的分数（用于调试）
        /// </summary>
        public int GetScoreAtRank(int rank)
        {
            if (rank < 1 || rank > RankModule.MaxRank)
            {
                return 0;
            }

            return scores[rank - 1];
        }
    }
}

