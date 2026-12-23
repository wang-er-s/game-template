using Nino.Core;
using Sirenix.OdinInspector;

namespace ET
{
    [NinoType]
    public interface IRewardConfig
    {
        BackpackUpdateEvent GetRewardEvent();
    }

    [LabelText("金币")]
    public class CoinRewardConfig : IRewardConfig
    {
        public int Count;
        public BackpackUpdateEvent GetRewardEvent()
        {
            var result = new BackpackUpdateEvent();
            result.Id2Count.Add(BackpackModuleData.CoinConfigId, this.Count);
            result.NeedUITIps = true;
            return result;
        }
    }

    [LabelText("钻石")]
    public class DiamondRewardConfig : IRewardConfig
    {
        public int Count;
        public BackpackUpdateEvent GetRewardEvent()
        {
            var result = new BackpackUpdateEvent();
            result.Id2Count.Add(BackpackModuleData.DiamondConfigId, this.Count);
            result.NeedUITIps = true;
            return result;
        }
    }

    [LabelText("道具")]
    public class PropRewardConfig : IRewardConfig
    {
        public long Id;
        public int Count;
        public BackpackUpdateEvent GetRewardEvent()
        {
            var result = new BackpackUpdateEvent();
            result.Id2Count.Add(this.Id, this.Count);
            result.NeedUITIps = true;
            return result;
        }
    }
}