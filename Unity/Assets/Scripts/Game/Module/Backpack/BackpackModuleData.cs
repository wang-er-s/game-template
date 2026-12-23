using System.Collections.Generic;

namespace ET
{
    public class BackpackModuleData
    {
        public const long CoinConfigId = -7048020691123175423L;
        public const long DiamondConfigId = -7048020540799320063L;

        [DictionaryModuleData]
        public ObservableDictionary<long, BackpackItemInfo> BackpackItems = new();

        [EventModuleData]
        public int CoinCount;

        [EventModuleData]
        public int DiamondCount;
    }
}
