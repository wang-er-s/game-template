namespace ET
{
    [SaveDocument(GameModuleEnum.Achievement, 1)]
    public class AchievementModuleData
    {
        [ListModuleData]
        [SaveField(1)]
        public ObservableList<long> FinishAchi = new ObservableList<long>();
    }
}
