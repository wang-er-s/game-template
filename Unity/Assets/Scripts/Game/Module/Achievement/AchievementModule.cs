namespace ET
{
    [ComponentOf(typeof(Scene))]
    [GameModule((int)GameModuleEnum.Achievement, (int)GameModuleSortEnum.UnLock1)]
    [GetSetDataClass(typeof(AchievementModuleData))]
    public partial class AchievementModule : Entity, IAwake, IModule, IDestroy
    {
        private AchievementModuleData achievementModuleData;
        private readonly TargetProgressTracker progressTracker = new TargetProgressTracker();

        public void Awake()
        {
        }

        void IDestroy.Destroy()
        {
            this.UnbindData();
        }

        partial void OnUnbindData()
        {
            this.progressTracker.UnbindAll();
        }

        public async ETTask<bool> InitData(IPlayerDataStore store)
        {
            if (store == null)
            {
                return false;
            }
            if (!store.TryGetDocumentData(ModuleId, out AchievementModuleData data) || data == null)
            {
                return false;
            }

            this.BindData(data, store);
            if (store.IsNew(ModuleId))
            {
                this.MarkDirty();
            }
            this.LoadData();
            this.AddWatch();
            await ETTask.CompletedTask;
            return true;
        }

        public async ETTask AfterInitData()
        {
            this.PostData();
            await ETTask.CompletedTask;
        }

        private void LoadData()
        {
            this.progressTracker.ClearEntries();
            var achievementData = AchievementConfigFactory.Instance.GetAll();
            foreach (var data in achievementData.Values)
            {
                if (data?.Item == null)
                {
                    continue;
                }

                this.progressTracker.Register(data.Id, data.Item.Target, this.FinishAchi.Contains(data.Id));
            }
        }

        private void AddWatch()
        {
            var achievementData = AchievementConfigFactory.Instance.GetAll();
            foreach (var data in achievementData.Values)
            {
                if (data?.Item == null)
                {
                    continue;
                }

                this.progressTracker.BindWatch(data.Id, data.Item.Target, watchFinished: false, this.PublishAchievementProgressChanged);
            }
        }

        private void PublishAchievementProgressChanged(long id, bool canReceiveReward)
        {
            EventSystem.Instance.Publish(Root.Instance.ActivateScene(), new AchDataChangedEvent
            {
                Id = id,
                CanReceiveReward = canReceiveReward,
            });
        }

        public ShowAchData GetAchievement(long id)
        {
            var data = AchievementConfigFactory.Instance.Get(id);
            if (data?.Item == null || !this.progressTracker.TryGet(id, out TargetProgressEntry saveData))
            {
                return default;
            }

            return new ShowAchData
            {
                Id = id,
                CurValue = saveData.CurrentValue,
                TargetValue = saveData.TargetValue,
                RewardConfig = data.Item.RewardConfig,
                Desc = data.Item.Desc,
                CanReceiveReward = saveData.CanGetReward,
                IsFinish = saveData.IsFinish,
            };
        }

        /// <summary>
        /// 设置成就奖励已领取
        /// </summary>
        public bool ReceiveReward(long id)
        {
            var configData = AchievementConfigFactory.Instance.Get(id);
            if (configData?.Item == null)
            {
                return false;
            }

            if (!this.progressTracker.TryMarkFinished(id))
            {
                return false;
            }

            EventSystem.Instance.Publish(Root.Instance.ActivateScene(), configData.Item.RewardConfig.GetRewardEvent());
            this.FinishAchi.Add(id);
            EventSystem.Instance.Publish(Root.Instance.ActivateScene(), new AchDataChangedEvent() { Id = id, Finish = true });
            return true;
        }

        public bool IsFinishAche(long id)
        {
            return this.progressTracker.IsFinished(id);
        }

        public bool HasAchievementCanReceiveReward()
        {
            return this.progressTracker.HasCanReceiveReward();
        }
    }

    public struct ShowAchData
    {
        public long Id;
        public int CurValue;
        public int TargetValue;
        public IRewardConfig RewardConfig;
        public string Desc;
        public bool CanReceiveReward;
        public bool IsFinish;
    }
}
