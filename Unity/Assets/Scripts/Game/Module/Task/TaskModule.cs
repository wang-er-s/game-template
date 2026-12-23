using System;
using System.Collections.Generic;

namespace ET
{
    [ComponentOf(typeof(Scene))]
    [GameModule((int)GameModuleEnum.Task, (int)GameModuleSortEnum.UnLock1)]
    [GetSetDataClass(typeof(TaskModuleData))]
    public partial class TaskModule : Entity, IAwake, IModule, IDestroy
    {
        private TaskModuleData taskModuleData;
        private readonly TargetProgressTracker progressTracker = new TargetProgressTracker();
        private readonly List<UnRegister> cycleWatcherHandles = new List<UnRegister>();

        public void Awake()
        {
        }

        void IDestroy.Destroy()
        {
            this.UnbindData();
        }

        partial void OnUnbindData()
        {
            this.UnbindWatchers();
        }

        private void UnbindWatchers()
        {
            this.progressTracker.UnbindAll();
            for (int i = 0; i < this.cycleWatcherHandles.Count; i++)
            {
                this.cycleWatcherHandles[i].Invoke();
            }

            this.cycleWatcherHandles.Clear();
        }

        public ETTask<bool> InitData(IPlayerDataStore store)
        {
            return this.InitData(store, DateTime.UtcNow);
        }

        public async ETTask<bool> InitData(IPlayerDataStore store, DateTime utcNow)
        {
            if (store == null)
            {
                return false;
            }
            if (!store.TryGetDocumentData(ModuleId, out TaskModuleData data) || data == null)
            {
                return false;
            }

            this.BindData(data, store);
            this.LoadData(utcNow);
            await ETTask.CompletedTask;
            return true;
        }

        public async ETTask AfterInitData()
        {
            this.PostData();
            await ETTask.CompletedTask;
        }

        private void LoadData(DateTime utcNow)
        {
            this.progressTracker.ClearEntries();
            var taskConfigs = TaskConfigFactory.Instance.GetAll();
            foreach (var config in taskConfigs.Values)
            {
                this.progressTracker.Register(config.Id, config.Config.Target, this.CheckTaskFinish(config));
            }

            this.ApplyCycleIfNeeded(utcNow);
            this.AddWatch();
        }

        /// <summary>
        /// 添加任务监听器
        /// </summary>
        private void AddWatch()
        {
            var taskData = TaskConfigFactory.Instance.GetAll();
            foreach (var data in taskData.Values)
            {
                this.progressTracker.BindWatch(data.Id, data.Config.Target, watchFinished: true, this.PublishTaskProgressChanged);
            }
        }

        private void PublishTaskProgressChanged(long id, bool canReceiveReward)
        {
            EventSystem.Instance.Publish(Root.Instance.ActivateScene(), new TaskDataChangedEvent
            {
                Id = id,
                CanReceiveReward = canReceiveReward,
            });
        }

        public bool ReceiveReward(long id)
        {
            var configData = TaskConfigFactory.Instance.Get(id);
            if (configData?.Config == null)
            {
                return false;
            }

            if (!this.progressTracker.TryMarkFinished(id))
            {
                return false;
            }

            EventSystem.Instance.Publish(Root.Instance.ActivateScene(), configData.Config.RewardConfig.GetRewardEvent());
            this.AddFinishTask(configData);

            EventSystem.Instance.Publish(Root.Instance.ActivateScene(), new TaskDataChangedEvent() { Id = id, Finish = true });
            return true;
        }

        public bool HasTaskCanReceiveReward()
        {
            return this.progressTracker.HasCanReceiveReward();
        }

        public ShowTaskData GetTask(long id)
        {
            var config = TaskConfigFactory.Instance.Get(id);
            if (config?.Config == null || !this.progressTracker.TryGet(id, out TargetProgressEntry saveData))
            {
                return default;
            }

            return new ShowTaskData
            {
                Id = saveData.Id,
                CurValue = saveData.CurrentValue,
                TargetValue = saveData.TargetValue,
                RewardConfig = config.Config.RewardConfig,
                Desc = config.Config.Desc,
                CanReceiveReward = saveData.CanGetReward,
                IsFinish = saveData.IsFinish,
                RefreshCycle = config.RefreshCycle
            };
        }

        public ListComponent<ShowTaskData> GetTasksByCycle(TimeWheelCycle cycle)
        {
            var result = ListComponent<ShowTaskData>.Create();
            foreach (TargetProgressEntry saveData in this.progressTracker.Entries)
            {
                var config = TaskConfigFactory.Instance.Get(saveData.Id);
                if (config == null || config.RefreshCycle != cycle)
                {
                    continue;
                }

                result.Add(GetTask(saveData.Id));
            }

            return result;
        }

        public bool IsTaskFinish(long id)
        {
            return this.progressTracker.IsFinished(id);
        }

        /// <summary>
        /// 按 UTC 周期边界幂等刷新任务：同周期内重复调用不清理，跨周期只清理一次并持久化边界。
        /// </summary>
        public void ApplyCycleIfNeeded(DateTime utcNow)
        {
            DateTime now = CycleBoundary.NormalizeUtc(utcNow);
            this.ApplyCyclePeriodIfNeeded(TimeWheelCycle.Daily, this.DailyLastResetUtcTicks, ticks => this.DailyLastResetUtcTicks = ticks, now);
            this.ApplyCyclePeriodIfNeeded(TimeWheelCycle.Weekly, this.WeeklyLastResetUtcTicks, ticks => this.WeeklyLastResetUtcTicks = ticks, now);
            this.ApplyCyclePeriodIfNeeded(TimeWheelCycle.Monthly, this.MonthlyLastResetUtcTicks, ticks => this.MonthlyLastResetUtcTicks = ticks, now);
        }

        private void ApplyCyclePeriodIfNeeded(TimeWheelCycle cycle, long lastResetUtcTicks, Action<long> setLastResetUtcTicks, DateTime now)
        {
            if (CycleBoundary.IsInCurrentPeriod(cycle, lastResetUtcTicks, now))
            {
                return;
            }

            bool hadBoundary = IsValidUtcTicks(lastResetUtcTicks);
            setLastResetUtcTicks(now.Ticks);
            if (hadBoundary)
            {
                this.ResetCycleTasks(cycle);
            }
        }

        public void OnCycleRefresh(TimeWheelCycle cycle, DateTime utcNow)
        {
            switch (cycle)
            {
                case TimeWheelCycle.Daily:
                case TimeWheelCycle.Weekly:
                case TimeWheelCycle.Monthly:
                    this.ApplyCycleIfNeeded(utcNow);
                    break;
                default:
                    this.ResetCycleTasks(cycle);
                    break;
            }
        }

        private void ResetCycleTasks(TimeWheelCycle cycle)
        {
            foreach (TargetProgressEntry saveData in this.progressTracker.Entries)
            {
                var config = TaskConfigFactory.Instance.Get(saveData.Id);
                if (config == null || config.RefreshCycle != cycle)
                {
                    continue;
                }

                this.progressTracker.Reset(saveData.Id);
                this.RemoveFinishTask(config);
                this.PublishTaskProgressChanged(saveData.Id, false);
            }
        }

        private static bool IsValidUtcTicks(long ticks)
        {
            return ticks > 0 && ticks <= DateTime.MaxValue.Ticks;
        }
    }
}
