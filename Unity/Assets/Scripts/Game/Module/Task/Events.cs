namespace ET
{
    public struct TaskDataChangedEvent
    {
        public long Id;
        public bool Finish;
        public bool CanReceiveReward;
    }

    public struct TaskRewardReceivedEvent
    {
        public long Id;
    }

    public struct TaskCycleRefreshedEvent
    {
        public TimeWheelCycle Cycle;
    }

    public struct ShowTaskData
    {
        public long Id;
        public int CurValue;
        public int TargetValue;
        public IRewardConfig RewardConfig;
        public string Desc;
        public bool CanReceiveReward;
        public TimeWheelCycle RefreshCycle;
        public bool IsFinish;
    }
}