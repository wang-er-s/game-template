using System.Collections.Generic;
using System.Linq;

namespace ET
{
    [Config]
    public class AchievementConfigFactory : Singleton<AchievementConfigFactory>, IConfig
    {
        public const string SavePath = "Assets/Res/Config/CustomConfig/AchievementConfigFactory.bytes";

        private Dictionary<long, AchievementConfig> dict;
        private Dictionary<string, List<AchievementConfig>> groupDict;
        private List<AchievementConfig> list;
        public IReadOnlyList<AchievementConfig> List => list;

        public AchievementConfigFactory(byte[] bytes)
        {
            list = SerializeHelper.Deserialize<List<AchievementConfig>>(bytes);
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            dict = list.ToDictionary(t => t.Id, t => t);
            EndInit();
        }

        public override void EndInit()
        {
            this.groupDict = new();
            foreach (var item in list)
            {
                if (!this.groupDict.ContainsKey(item.GroupId))
                {
                    this.groupDict.Add(item.GroupId, new List<AchievementConfig>());
                }

                this.groupDict[item.GroupId].Add(item);
            }

            foreach (var items in this.groupDict.Values)
            {
                items.Sort((a, b) => a.GroupIndex.CompareTo(b.GroupIndex));
            }
        }

        public AchievementConfig Get(long id)
        {
            this.dict.TryGetValue(id, out AchievementConfig AchievementData);

            if (AchievementData == null)
            {
                Log.Error($"配置找不到，配置表名: {nameof(AchievementData)}，配置id: {id}");
            }

            return AchievementData;
        }

        public List<AchievementConfig> GetGroup(string groupId)
        {
            this.groupDict.TryGetValue(groupId, out List<AchievementConfig> AchievementData);

            if (AchievementData == null)
            {
                Log.Error($"配置找不到，配置表名: {nameof(AchievementData)}，配置Group: {groupId}");
            }

            return AchievementData;
        }

        public bool Contain(long id)
        {
            return this.dict.ContainsKey(id);
        }

        public IReadOnlyDictionary<long, AchievementConfig> GetAll()
        {
            return this.dict;
        }

#if UNITY_EDITOR
        public void EditorSetDic(Dictionary<long, AchievementConfig> dic)
        {
            this.dict = dic;
            list = dic.Values.ToList();
        }
#endif
        public void ResolveRef()
        {
        }

        public IReadOnlyDictionary<string, List<AchievementConfig>> GetAllGroups()
        {
            return this.groupDict;
        }
    }
}