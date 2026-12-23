using System.Collections.Generic;
using System.Linq;

namespace ET
{
    [Config]
    public class TaskConfigFactory : Singleton<TaskConfigFactory>, IConfig
    {
        public const string SavePath = "Assets/Res/Config/CustomConfig/TaskConfigFactory.bytes";

        private Dictionary<long, TaskConfig> dict;
        private List<TaskConfig> list;
        public IReadOnlyList<TaskConfig> List => list;

        public TaskConfigFactory(byte[] bytes)
        {
            list = SerializeHelper.Deserialize<List<TaskConfig>>(bytes);
            Init();
        }

        public void Merge(object o)
        {
            TaskConfigFactory taskConfigFactory = o as TaskConfigFactory;
            foreach (var config in taskConfigFactory.list)
            {
                this.list.Add(config);
            }
        }

        public TaskConfig Get(long id)
        {
            this.dict.TryGetValue(id, out TaskConfig TaskData);

            if (TaskData == null)
            {
                Log.Error($"配置找不到，配置表名: {nameof(TaskData)}，配置id: {id}");
            }

            return TaskData;
        }

        private void Init()
        {
            this.dict = this.list.ToDictionary(config => config.Id);
        }

        public IReadOnlyDictionary<long, TaskConfig> GetAll()
        {
            return this.dict;
        }

        public void ResolveRef()
        {
        }
    }
}