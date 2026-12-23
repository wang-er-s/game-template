using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 排行榜算法工具类
    /// 提供高效的排名计算方法
    /// </summary>
    public static class RankAlgorithm
    {
        /// <summary>
        /// 使用二分查找计算排名（分数降序排列）
        /// 时间复杂度：O(log n)
        /// </summary>
        /// <param name="scores">已排序的分数列表（降序）</param>
        /// <param name="targetScore">目标分数</param>
        /// <returns>排名（从1开始）</returns>
        public static int BinarySearchRank(List<int> scores, int targetScore)
        {
            if (scores == null || scores.Count == 0)
            {
                return 1;
            }
            
            // 如果分数高于第一名，则排名为1
            if (targetScore > scores[0])
            {
                return 1;
            }
            
            // 如果分数低于最后一名，则排名为总数+1
            if (targetScore < scores[^1])
            {
                return scores.Count + 1;
            }
            
            // 二分查找
            int left = 0;
            int right = scores.Count - 1;
            
            while (left <= right)
            {
                int mid = left + (right - left) / 2;
                
                if (scores[mid] > targetScore)
                {
                    // 目标分数更低，在右半部分
                    left = mid + 1;
                }
                else if (scores[mid] < targetScore)
                {
                    // 目标分数更高，在左半部分
                    right = mid - 1;
                }
                else
                {
                    // 找到相同分数，返回该位置的排名
                    // 注意：如果有相同分数，返回第一个出现的排名
                    return mid + 1;
                }
            }
            
            // 未找到完全相同的分数，left就是插入位置
            // 插入位置即为排名（+1是因为排名从1开始）
            return left + 1;
        }
        
        /// <summary>
        /// 线性查找排名（用于调试或小数据集）
        /// 时间复杂度：O(n)
        /// </summary>
        /// <param name="scores">已排序的分数列表（降序）</param>
        /// <param name="targetScore">目标分数</param>
        /// <returns>排名（从1开始）</returns>
        public static int LinearSearchRank(List<int> scores, int targetScore)
        {
            if (scores == null || scores.Count == 0)
            {
                return 1;
            }
            
            if (targetScore > scores[0])
            {
                return 1;
            }
            
            if (targetScore < scores[^1])
            {
                return scores.Count + 1;
            }
            
            for (int i = 0; i < scores.Count; i++)
            {
                if (scores[i] <= targetScore)
                {
                    return i + 1;
                }
            }
            
            return scores.Count + 1;
        }
    }
}

