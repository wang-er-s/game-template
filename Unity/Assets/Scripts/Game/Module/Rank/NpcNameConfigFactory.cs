using System.Collections.Generic;

namespace ET
{
    [JsonConfig]
    public class NpcNameConfigFactory : Singleton<NpcNameConfigFactory>, IConfig
    {
        private Dictionary<int, NpcNameConfig> dict;
        private List<string> UsName1List = new List<string>();
        private List<string> UsName2List = new List<string>();
        private List<string> UsName3List = new List<string>();
        private List<string> UsName4List = new List<string>();

        public NpcNameConfigFactory(string json)
        {
            dict = SerializeHelper.FromJson<Dictionary<int, NpcNameConfig>>(json);
            EndInit();
        }

        public override void EndInit()
        {
            foreach (var kvp in dict)
            {
                UsName1List.Add(kvp.Value.UsName1);
                UsName2List.Add(kvp.Value.UsName2);
                UsName3List.Add(kvp.Value.EnName1);
                UsName4List.Add(kvp.Value.EnName2);
            }
        }

        public NpcNameConfig Get(int id)
        {
            this.dict.TryGetValue(id, out NpcNameConfig NpcNameConfig);

            if (NpcNameConfig == null)
            {
                Log.Error($"配置找不到，配置表名: {nameof(NpcNameConfig)}，配置id: {id}");
            }

            return NpcNameConfig;
        }

        public string GetRankNameByRank(int rank)
        {
            var a = rank % 400;
            var b = a / 100;
            if (b == 0)
            {
                return UsName1List[a % 100] + " " + UsName2List[a % 100];
            }
            else if (b == 1)
            {
                return UsName2List[a % 100];
            }
            else if (b == 2)
            {
                return UsName3List[a % 100] + " " + UsName4List[a % 100];
            }

            return UsName4List[a % 100];
        }

        public bool Contain(int id)
        {
            return this.dict.ContainsKey(id);
        }

        public IReadOnlyDictionary<int, NpcNameConfig> GetAll()
        {
            return this.dict;
        }

        public void ResolveRef()
        {
        }
    }
}