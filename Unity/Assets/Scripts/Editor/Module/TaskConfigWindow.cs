using System.Collections.Generic;
using System.IO;
using ET;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public class TaskConfigWindow : OdinEditorWindow
    {
        [LabelText("任务配置列表")]
        [ListDrawerSettings(AddCopiesLastElement = true, CustomAddFunction = nameof(CustomAdd))]
        public List<TaskConfig> TaskConfigs = new();

        [MenuItem("Tools/配置/TaskConfigWindow")]
        private static void OpenWindow()
        {
            var config = GetWindow<TaskConfigWindow>();
            config.LoadData();
        }

        [Button("保存配置", ButtonSizes.Large)]
        private void SaveData()
        {
            foreach (var taskConfig in this.TaskConfigs)
            {
                EditorConfigHelper.TriggerBeforeSerialize(taskConfig);
            }

            File.WriteAllBytes(TaskConfigFactory.SavePath, SerializeHelper.Serialize(this.TaskConfigs));
            AssetDatabase.Refresh();
        }
        
        private void CustomAdd()
        {
            var newConfig = new TaskConfig();
            newConfig.Id = IdGenerater.Instance.GenerateId();
            this.TaskConfigs.Add(newConfig);
        }

        [Button("加载配置", ButtonSizes.Large)]
        private void LoadData()
        {
            if (File.Exists(TaskConfigFactory.SavePath))
            {
                var json = File.ReadAllBytes(TaskConfigFactory.SavePath);
                this.TaskConfigs = SerializeHelper.Deserialize<List<TaskConfig>>(json);
                foreach (var taskConfig in this.TaskConfigs)
                {
                    EditorConfigHelper.TriggerAfterDeserialize(taskConfig);
                }
            }
        }
    }
}