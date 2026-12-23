namespace ET
{
    [SaveDocument(GameModuleEnum.SignIn, 2)]
    public class SignInModuleData
    {
        /// <summary>
        /// 已签到日期（UTC 当日零点的 Ticks）
        /// </summary>
        [ListModuleData]
        [SaveField(1)]
        public ObservableList<long> SignInUtcTicks = new ObservableList<long>();

        [NoEventModuleData]
        [SaveField(2)]
        public int SignInRounds;
    }
}
