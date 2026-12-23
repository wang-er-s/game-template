using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace ET
{
    /// <summary>
    /// Editor Only: 成就组配置，用于在编辑器中按组管理成就
    /// </summary>
    public class AchievementGroupConfig
    {
        [ReadOnly]
        public long Id;

        [LabelText("组ID")]
        [ReadOnly]
        public string GroupId;

        [LabelText("成就列表")]
        [ListDrawerSettings(ListElementLabelName = "@\"[\" + GroupIndex + \"] ID: \" + Id + \" - \" + Item.Desc",
            CustomAddFunction = nameof(AddNewAchievement))]
        public List<AchievementConfig> Achievements = new List<AchievementConfig>();

#if UNITY_EDITOR
        private void AddNewAchievement()
        {
            AchievementConfig newAchievement = null;
            if (this.Achievements.Count <= 0)
            {
                newAchievement = new AchievementConfig
                {
                    GroupId = this.GroupId,
                    Item = new AchievementItemConfig()
                };
            }
            else
            {
                newAchievement = SerializeHelper.Deserialize<AchievementConfig>(SerializeHelper.Serialize(this.Achievements[^1]));
            }

            newAchievement.Id = IdGenerater.Instance.GenerateId();
            newAchievement.GroupIndex = this.Achievements.Count - 1;

            EditorConfigHelper.TriggerAfterDeserialize(newAchievement);
            this.Achievements.Add(newAchievement);
        }
#endif
    }

    /// <summary>
    /// 成就组配置编辑器
    /// </summary>
    public class AchievementGroupConfigEditor : BaseConfigSo<AchievementGroupConfig>
    {
        protected override bool AutoGenId => false; // 组ID不自动生成
        protected override bool LoadFromFile => false;
        protected override string CachePath => AchievementConfigFactory.SavePath;

        [Button("从配置文件加载", ButtonSizes.Large)]
        [PropertyOrder(-1)]
        private void LoadFromConfigFile()
        {
            if (!EditorUtility.DisplayDialog("提示", "确定要从配置文件加载吗？这将覆盖当前未保存的修改！", "确定", "取消"))
            {
                return;
            }

            if (!File.Exists(this.CachePath))
            {
                EditorUtility.DisplayDialog("错误", "配置文件不存在！", "确定");
                return;
            }

            // 读取全局配置文件
            var bytes = File.ReadAllBytes(this.CachePath);
            if (bytes.Length == 0)
            {
                EditorUtility.DisplayDialog("提示", "配置文件为空！", "确定");
                return;
            }

            var allAchievements = SerializeHelper.Deserialize<List<AchievementConfig>>(bytes);

            // 筛选出属于当前组的成就并按 GroupIndex 排序
            var groupAchievements = allAchievements
                    .Where(a => a.GroupId == this.ConfigData?.GroupId)
                    .OrderBy(a => a.GroupIndex)
                    .ToList();

            if (groupAchievements.Count == 0)
            {
                EditorUtility.DisplayDialog("提示", $"配置文件中没有找到 GroupId 为 '{this.ConfigData?.GroupId}' 的成就配置！", "确定");
                return;
            }

            // 重新规范化 GroupIndex（处理可能的间隔或重复）并触发反序列化后的处理
            for (int i = 0; i < groupAchievements.Count; i++)
            {
                var achievement = groupAchievements[i];
                achievement.GroupIndex = i;
                EditorConfigHelper.TriggerAfterDeserialize(achievement);
            }

            // 更新当前配置
            if (this.ConfigData == null)
            {
                this.ConfigData = new AchievementGroupConfig();
            }

            this.ConfigData.Achievements = groupAchievements;

            // 标记为已修改
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();

            EditorWindow.focusedWindow?.ShowNotification(new GUIContent($"加载成功，共 {groupAchievements.Count} 个成就"));
        }

        protected override void Save()
        {
            // 保存当前组的成就到总配置文件
            SaveToGlobalConfig();
        }

        protected override void SaveAll()
        {
            if (!EditorUtility.DisplayDialog("提示", "确定要保存所有成就配置吗？", "确定", "取消"))
            {
                return;
            }

            // 收集所有 AchievementGroupConfigEditor
            var guids = AssetDatabase.FindAssets($"t:{nameof(AchievementGroupConfigEditor)}");
            List<AchievementConfig> allAchievements = new List<AchievementConfig>();

            foreach (string guid in guids)
            {
                var groupEditor = AssetDatabase.LoadAssetAtPath<AchievementGroupConfigEditor>(AssetDatabase.GUIDToAssetPath(guid));
                if (groupEditor?.ConfigData?.Achievements != null)
                {
                    // 设置 GroupIndex 并触发序列化前的处理
                    for (int i = 0; i < groupEditor.ConfigData.Achievements.Count; i++)
                    {
                        var achievement = groupEditor.ConfigData.Achievements[i];
                        achievement.GroupIndex = i;
                        EditorConfigHelper.TriggerBeforeSerialize(achievement);
                    }

                    allAchievements.AddRange(groupEditor.ConfigData.Achievements);
                }
            }

            // 保存所有成就到总配置文件
            File.WriteAllBytes(this.CachePath, SerializeHelper.Serialize(allAchievements));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorWindow.focusedWindow?.ShowNotification(new GUIContent($"保存成功，共 {allAchievements.Count} 个成就"));
        }

        private void SaveToGlobalConfig()
        {
            // 读取现有配置
            List<AchievementConfig> allAchievements = new List<AchievementConfig>();
            if (File.Exists(this.CachePath))
            {
                var bytes = File.ReadAllBytes(this.CachePath);
                if (bytes.Length > 0)
                {
                    allAchievements = SerializeHelper.Deserialize<List<AchievementConfig>>(bytes);
                }
            }

            // 移除当前组的旧数据
            if (this.ConfigData?.Achievements != null)
            {
                var currentIds = this.ConfigData.Achievements.Select(a => a.Id).ToHashSet();
                allAchievements.RemoveAll(a => currentIds.Contains(a.Id));

                // 设置 GroupIndex 并添加当前组的新数据
                for (int i = 0; i < this.ConfigData.Achievements.Count; i++)
                {
                    var achievement = this.ConfigData.Achievements[i];
                    achievement.GroupIndex = i;
                    EditorConfigHelper.TriggerBeforeSerialize(achievement);
                }

                allAchievements.AddRange(this.ConfigData.Achievements);
            }

            // 保存
            File.WriteAllBytes(this.CachePath, SerializeHelper.Serialize(allAchievements));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorWindow.focusedWindow?.ShowNotification(new GUIContent("保存成功"));
        }
    }
}

