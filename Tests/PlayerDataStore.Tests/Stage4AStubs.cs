using System;
using System.Collections.Generic;

namespace ET
{
    public class AchievementConfig
    {
        public long Id;
        public string GroupId;
        public int GroupIndex;
        public AchievementItemConfig Item = new AchievementItemConfig();
    }

    public class AchievementItemConfig
    {
        public string Desc;
        public IAchievementTarget Target;
        public IRewardConfig RewardConfig;
    }

    public interface IAchievementTarget
    {
        int Value { get; }
    }

    public interface IAchievementIntTarget : IAchievementTarget
    {
        int TargetValue { get; }
    }

    public interface IAchievementBoolTarget : IAchievementTarget
    {
        bool TargetValue { get; }
    }

    public interface IAchievementModuleDataTarget : IAchievementTarget
    {
        int ModuleDataEvent { get; }
    }

    public class AchievementModuleDataIntTarget : IAchievementModuleDataTarget, IAchievementIntTarget
    {
        public int moduleDataEvent;
        public int targetValue;
        public int ModuleDataEvent => this.moduleDataEvent;
        public int TargetValue => this.targetValue;
        public int Value => this.targetValue;
    }

    public class AchievementModuleDataBoolTarget : IAchievementModuleDataTarget, IAchievementBoolTarget
    {
        public int moduleDataEvent;
        public bool targetValue;
        public int ModuleDataEvent => this.moduleDataEvent;
        public bool TargetValue => this.targetValue;
        public int Value => 1;
    }

    public class AchievementModuleDataListTarget : IAchievementModuleDataTarget, IAchievementIntTarget
    {
        public int moduleDataEvent;
        public int targetValue;
        public int ModuleDataEvent => this.moduleDataEvent;
        public int TargetValue => this.targetValue;
        public int Value => this.targetValue;
    }

    public class AchievementConfigFactory
    {
        public static AchievementConfigFactory Instance { get; set; } = new AchievementConfigFactory();

        public readonly Dictionary<long, AchievementConfig> Dict = new Dictionary<long, AchievementConfig>();

        public AchievementConfig Get(long id)
        {
            this.Dict.TryGetValue(id, out AchievementConfig data);
            if (data == null)
            {
                Log.Error($"配置找不到，配置表名: {nameof(AchievementConfig)}，配置id: {id}");
            }
            return data;
        }

        public IReadOnlyDictionary<long, AchievementConfig> GetAll()
        {
            return this.Dict;
        }
    }

    public class TaskConfig
    {
        public long Id;
        public TimeWheelCycle RefreshCycle;
        public AchievementItemConfig Config;
    }

    public class TaskConfigFactory
    {
        public static TaskConfigFactory Instance { get; set; } = new TaskConfigFactory();

        public readonly Dictionary<long, TaskConfig> Dict = new Dictionary<long, TaskConfig>();

        public TaskConfig Get(long id)
        {
            this.Dict.TryGetValue(id, out TaskConfig data);
            if (data == null)
            {
                Log.Error($"配置找不到，配置表名: {nameof(TaskConfig)}，配置id: {id}");
            }
            return data;
        }

        public IReadOnlyDictionary<long, TaskConfig> GetAll()
        {
            return this.Dict;
        }
    }

    public struct BackpackUpdateEvent
    {
    }

    public interface IRewardConfig
    {
        BackpackUpdateEvent GetRewardEvent();
    }

    public class EventSystem
    {
        public static EventSystem Instance { get; } = new EventSystem();

        public readonly List<object> PublishedEvents = new List<object>();

        public void Publish<T>(Scene scene, T evt)
        {
            this.PublishedEvents.Add(evt);
        }
    }

    public static class Stage4AListExtensions
    {
        public static bool TryAddSingle<T>(this IList<T> selfList, T value)
        {
            if (selfList.Contains(value))
            {
                return false;
            }
            selfList.Add(value);
            return true;
        }

        public static bool TryRemove<T>(this IList<T> selfList, T value)
        {
            int index = selfList.IndexOf(value);
            if (index == -1)
            {
                return false;
            }
            selfList.RemoveAt(index);
            return true;
        }
    }

    public class ListComponent<T> : List<T>
    {
        public static ListComponent<T> Create()
        {
            return new ListComponent<T>();
        }
    }

    public class EventAttribute : BaseAttribute
    {
        public SceneType SceneType { get; }

        public EventAttribute(SceneType sceneType)
        {
            this.SceneType = sceneType;
        }
    }

    public abstract class AEvent<S, A>
    {
        protected abstract ETTask Run(S scene, A a);
    }

    public class FakeRankDataProvider : IRankDataProvider
    {
        public ETTask Initialize()
        {
            return ETTask.CompletedTask;
        }

        public RankData GetRankData(int rank)
        {
            return new RankData
            {
                PlayerId = "0",
                PlayerName = "NPC" + rank,
                Rank = rank,
                Score = 1000 - rank,
            };
        }

        public ListComponent<RankData> GetRankList(int startRank, int count)
        {
            var list = ListComponent<RankData>.Create();
            for (int i = 0; i < count; i++)
            {
                list.Add(this.GetRankData(startRank + i));
            }
            return list;
        }

        public int CalculatePlayerRank(string playerId, int score)
        {
            return Math.Max(1, 1000 - score);
        }
    }
}
