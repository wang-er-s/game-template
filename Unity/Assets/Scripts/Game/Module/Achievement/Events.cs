namespace ET
{
    public struct AchDataChangedEvent
    {
        public long Id;
        public bool CanReceiveReward;
        public bool Finish;
    }

    public struct AchGetRewardEvent
    {
        public long Id;
        public IRewardConfig RewardConfig;
    }
}