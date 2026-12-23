namespace ET
{
    [SaveDocument(GameModuleEnum.Task, 9)]
    public class TaskModuleData
    {
        [ListModuleData]
        [SaveField(1)]
        public ObservableList<long> DailyFinishTask = new ObservableList<long>();

        [NoEventModuleData]
        [SaveField(2)]
        public long DailyLastResetUtcTicks;

        [ListModuleData]
        [SaveField(3)]
        public ObservableList<long> WeeklyFinishTask = new ObservableList<long>();

        [NoEventModuleData]
        [SaveField(4)]
        public long WeeklyLastResetUtcTicks;

        [ListModuleData]
        [SaveField(5)]
        public ObservableList<long> MonthlyFinishTask = new ObservableList<long>();

        [NoEventModuleData]
        [SaveField(6)]
        public long MonthlyLastResetUtcTicks;

        [ListModuleData]
        [SaveField(7)]
        public ObservableList<long> OtherFinishTask = new ObservableList<long>();
        // tags 8-9 retired
    }
}
