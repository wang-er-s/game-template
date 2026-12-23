using System;
using System.Collections.Generic;

namespace ET
{
    internal sealed class TargetProgressEntry
    {
        public long Id;
        public int CurrentValue;
        public int TargetValue;
        public bool IsFinish;
        public bool CanGetReward => this.TargetValue > 0 && this.CurrentValue >= this.TargetValue && !this.IsFinish;
    }

    internal sealed class TargetProgressTracker
    {
        private readonly Dictionary<long, TargetProgressEntry> entries = new Dictionary<long, TargetProgressEntry>();
        private readonly List<UnRegister> watcherHandles = new List<UnRegister>();

        public IReadOnlyCollection<TargetProgressEntry> Entries => this.entries.Values;

        public void ClearEntries()
        {
            this.entries.Clear();
        }

        public void Register(long id, IAchievementTarget target, bool isFinish)
        {
            this.entries.Add(id, new TargetProgressEntry
            {
                Id = id,
                TargetValue = ResolveTargetValue(target),
                IsFinish = isFinish,
            });
        }

        public void BindWatch(long id, IAchievementTarget target, bool watchFinished, Action<long, bool> onProgressChanged)
        {
            if (!this.entries.TryGetValue(id, out TargetProgressEntry entry))
            {
                return;
            }

            if (!watchFinished && entry.IsFinish)
            {
                return;
            }

            if (target is not IAchievementModuleDataTarget moduleDataTarget)
            {
                return;
            }

            ModuleDataWatcherComponent watcher = ModuleDataWatcherComponent.Instance;
            int eventName = moduleDataTarget.ModuleDataEvent;

            switch (target)
            {
                case AchievementModuleDataIntTarget:
                case AchievementModuleDataListTarget:
                    this.watcherHandles.Add(watcher.AddWatch<int>(eventName, SceneType.All,
                        (_, arg) => this.RefreshProgress(id, arg.NewValue, onProgressChanged)));
                    break;
                case AchievementModuleDataBoolTarget boolTarget:
                    this.watcherHandles.Add(watcher.AddWatch<bool>(eventName, SceneType.All,
                        (_, arg) =>
                        {
                            if (arg.NewValue == boolTarget.TargetValue)
                            {
                                this.RefreshProgress(id, true, onProgressChanged);
                            }
                        }));
                    break;
                default:
                    Log.Error("不能直接继承 IAchievementModuleDataTarget");
                    break;
            }
        }

        public bool TryGet(long id, out TargetProgressEntry entry)
        {
            return this.entries.TryGetValue(id, out entry);
        }

        public bool IsFinished(long id)
        {
            return this.entries.TryGetValue(id, out TargetProgressEntry entry) && entry.IsFinish;
        }

        public bool HasCanReceiveReward()
        {
            foreach (TargetProgressEntry entry in this.entries.Values)
            {
                if (entry.CanGetReward)
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryMarkFinished(long id)
        {
            if (!this.entries.TryGetValue(id, out TargetProgressEntry entry) || !entry.CanGetReward)
            {
                return false;
            }

            entry.IsFinish = true;
            return true;
        }

        public void Reset(long id)
        {
            if (!this.entries.TryGetValue(id, out TargetProgressEntry entry))
            {
                return;
            }

            entry.IsFinish = false;
            entry.CurrentValue = 0;
        }

        public void UnbindAll()
        {
            // Keep entries intact so post-Destroy queries still read frozen progress.
            for (int i = 0; i < this.watcherHandles.Count; i++)
            {
                this.watcherHandles[i].Invoke();
            }

            this.watcherHandles.Clear();
        }

        private void RefreshProgress(long id, int currentValue, Action<long, bool> onProgressChanged)
        {
            if (!this.entries.TryGetValue(id, out TargetProgressEntry entry) || entry.IsFinish)
            {
                return;
            }

            entry.CurrentValue = currentValue;
            onProgressChanged?.Invoke(id, entry.CanGetReward);
        }

        private void RefreshProgress(long id, bool finish, Action<long, bool> onProgressChanged)
        {
            if (!this.entries.TryGetValue(id, out TargetProgressEntry entry) || entry.IsFinish)
            {
                return;
            }

            entry.CurrentValue = finish ? 1 : 0;
            onProgressChanged?.Invoke(id, entry.CanGetReward);
        }

        private static int ResolveTargetValue(IAchievementTarget target)
        {
            switch (target)
            {
                case IAchievementIntTarget intTarget:
                    return intTarget.TargetValue;
                case IAchievementBoolTarget:
                    return 1;
                default:
                    Log.Error("必须有一个目标值");
                    return 0;
            }
        }
    }
}
