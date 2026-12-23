namespace ET
{
    /// <summary>
    /// 排行榜模块
    /// 使用策略模式支持多种数据源（假数据、服务器数据）
    /// </summary>
    [ComponentOf(typeof(Scene))]
    [GameModule((int)GameModuleEnum.Rank, (int)GameModuleSortEnum.UnLock2)]
    [GetSetDataClass(typeof(RankModuleData))]
    public partial class RankModule : Entity, IAwake, IModule, IDestroy
    {
        /// <summary>
        /// 模块数据
        /// </summary>
        private RankModuleData rankModuleData;

        /// <summary>
        /// 数据提供者（策略模式）
        /// </summary>
        private IRankDataProvider dataProvider;

        /// <summary>
        /// 玩家排名数据缓存
        /// </summary>
        private RankData cachedPlayerRank;

        public const int MaxRank = 1000;

        /// <summary>
        /// 每提升多少排名可以领取一次奖励
        /// </summary>
        public const int RewardInterval = 10;

        public void Awake()
        {
        }

        void IDestroy.Destroy()
        {
            this.UnbindData();
        }

        public async ETTask<bool> InitData(IPlayerDataStore store)
        {
            if (store == null)
            {
                return false;
            }
            if (!store.TryGetDocumentData(ModuleId, out RankModuleData data) || data == null)
            {
                return false;
            }

            this.BindData(data, store);
            if (store.IsNew(ModuleId))
            {
                this.MarkDirty();
            }
            await this.InitializeDataProvider();
            return true;
        }

        public async ETTask AfterInitData()
        {
            this.PostData();
            await ETTask.CompletedTask;
        }

        /// <summary>
        /// 初始化数据提供者
        /// </summary>
        private async ETTask InitializeDataProvider()
        {
            switch (this.rankModuleData.ProviderType)
            {
                case RankProviderType.Fake:
                    this.dataProvider = new FakeRankDataProvider();
                    break;

                case RankProviderType.Server:
                    this.dataProvider = null;
                    break;
            }

            if (this.dataProvider != null)
            {
                await this.dataProvider.Initialize();
            }
        }

        /// <summary>
        /// 获取指定排名的数据
        /// </summary>
        /// <param name="rank">排名（从1开始）</param>
        /// <returns>排行榜数据</returns>
        public RankData GetRankData(int rank)
        {
            if (rank == cachedPlayerRank?.Rank)
            {
                return cachedPlayerRank;
            }

            return this.dataProvider?.GetRankData(rank);
        }

        /// <summary>
        /// 获取排行榜列表（分页）
        /// </summary>
        /// <param name="startRank">起始排名</param>
        /// <param name="count">获取数量</param>
        /// <returns>排行榜数据列表</returns>
        public ListComponent<RankData> GetRankList(int startRank, int count)
        {
            return this.dataProvider?.GetRankList(startRank, count);
        }

        /// <summary>
        /// 获取玩家排名
        /// </summary>
        /// <param name="score">玩家分数</param>
        /// <returns>玩家排名数据</returns>
        public RankData GetPlayerRank(int score)
        {
            if (this.dataProvider == null)
            {
                return null;
            }

            var playerId = this.GetPlayerId();

            // 计算排名
            int newRank = this.dataProvider.CalculatePlayerRank(playerId, score);

            // 创建或更新玩家排名数据
            if (this.cachedPlayerRank == null)
            {
                this.cachedPlayerRank = new RankData
                {
                    PlayerId = playerId,
                    PlayerName = this.GetPlayerName(),
                    IsPlayer = true,
                };
            }

            int oldRank = this.cachedPlayerRank.Rank;
            this.cachedPlayerRank.Rank = newRank;
            this.cachedPlayerRank.Score = score;

            if (this.BestRank == 0 || newRank < this.BestRank)
            {
                this.BestRank = newRank;
            }

            // 检测排名变化并发布事件
            if (oldRank != newRank && oldRank != 0)
            {
                EventSystem.Instance.Publish(this.Scene(), new PlayerRankChangedEvent
                {
                    OldRank = oldRank,
                    NewRank = newRank,
                    Score = score
                });
            }

            return this.cachedPlayerRank;
        }

        /// <summary>
        /// 切换数据提供者类型
        /// </summary>
        /// <param name="providerType">新的提供者类型</param>
        public async ETTask SwitchProvider(RankProviderType providerType)
        {
            if (this.rankModuleData.ProviderType == providerType)
            {
                Log.Warning($"数据提供者类型未变化: {providerType}");
                return;
            }

            EntityRef<RankModule> selfRef = this;
            this.ProviderType = providerType;
            await this.InitializeDataProvider();
            RankModule self = selfRef;
            if (self == null || self.IsDisposed)
            {
                return;
            }

            // 清空缓存
            self.cachedPlayerRank = null;

            // 发布数据刷新事件
            EventSystem.Instance.Publish(self.Scene(), new RankDataChangedEvent());
        }

        /// <summary>
        /// 检查当前排名是否可以领取奖励
        /// </summary>
        /// <param name="currentRank">当前玩家排名</param>
        /// <returns>是否可以领取</returns>
        public bool CanReceiveReward(int currentRank)
        {
            if (currentRank <= 0 || currentRank >= MaxRank)
            {
                return false;
            }

            // 计算目标奖励排名
            int targetRewardRank = this.GetNextRewardRank();
            if (targetRewardRank <= 0)
            {
                return false;
            }

            // 当前排名达到或超过目标奖励排名时可以领取
            return currentRank <= targetRewardRank;
        }

        /// <summary>
        /// 领取奖励
        /// </summary>
        /// <param name="currentRank">当前玩家排名</param>
        /// <returns>是否领取成功</returns>
        public bool ReceiveReward(int currentRank)
        {
            if (!this.CanReceiveReward(currentRank))
            {
                Log.Warning($"无法领取奖励，当前排名: {currentRank}，需要排名: {this.GetNextRewardRank()}");
                return false;
            }

            // 更新已领取奖励的排名
            var lastRewardRank = this.GetNextRewardRank();

            // 同步到父模块的数据中
            this.HasRewardRank = lastRewardRank;
            // 发布奖励领取事件
            EventSystem.Instance.Publish(this.Scene(), new RankRewardReceivedEvent
            {
                RewardRank = lastRewardRank,
                RewardDesc = $"达到第{lastRewardRank}名奖励"
            });

            return true;
        }

        /// <summary>
        /// 获取下一个可以领取奖励的目标排名
        /// </summary>
        /// <returns>目标排名</returns>
        public int GetNextRewardRank()
        {
            if (this.HasRewardRank <= 1)
            {
                return 0;
            }

            // 计算下一个奖励点：当前已领取排名 - 奖励间隔
            int nextRank = this.HasRewardRank - RewardInterval;

            // 确保不小于1
            return nextRank < 1 ? 1 : nextRank;
        }

        public int LastRank => MaxRank;

        private string GetPlayerId()
        {
            var playerModule = this.Root().GetComponent<PlayerModule>();
            return playerModule?.UserId;
        }

        private string GetPlayerName()
        {
            var playerModule = this.Root().GetComponent<PlayerModule>();
            return playerModule?.Name;
        }
    }
}
