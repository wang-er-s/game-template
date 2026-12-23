using System.Collections.Generic;
using System.IO;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public class AchievementConfigWindow : BaseConfigEditorWindow<string, AchievementConfigWindow.AchievementGroupShow>
    {
        private Dictionary<string, AchievementGroupShow> groupDict;

        [MenuItem("Tools/配置/AchievementConfigWindow")]
        private static void CreateWindow()
        {
            var window = CreateInstance<AchievementConfigWindow>();
            window.InitializeData();
            window.Show();
        }

        protected override bool EnableNewCategoryCreation => true;

        protected override void InitializeData()
        {
            this.groupDict = new Dictionary<string, AchievementGroupShow>();

            // 从 AssetDatabase 加载所有 AchievementGroupConfigEditor 资源
            var guids = AssetDatabase.FindAssets("t:AchievementGroupConfigEditor");
            foreach (string guid in guids)
            {
                var groupEditor = AssetDatabase.LoadAssetAtPath<AchievementGroupConfigEditor>(AssetDatabase.GUIDToAssetPath(guid));
                if (groupEditor?.ConfigData != null)
                {
                    EditorConfigHelper.TriggerAfterDeserialize(groupEditor.ConfigData);
                    this.AddGroupToDict(groupEditor);
                }
            }
        }

        private void AddGroupToDict(AchievementGroupConfigEditor groupEditor)
        {
            var groupId = string.IsNullOrEmpty(groupEditor.ConfigData.GroupId) ? "未分组" : groupEditor.ConfigData.GroupId;

            if (!this.groupDict.ContainsKey(groupId))
            {
                var groupShow = new AchievementGroupShow(groupId, this);
                groupShow.GroupEditor = groupEditor;
                this.groupDict.Add(groupId, groupShow);
            }
        }

        public override Dictionary<string, AchievementGroupShow> GetCategoryDict()
        {
            return this.groupDict;
        }

        public override void InitializeNewCategoryShow(AchievementGroupShow categoryShow)
        {
            // 创建新的组配置编辑器
            var groupEditor = ScriptableObject.CreateInstance<AchievementGroupConfigEditor>();
            groupEditor.ConfigData = new AchievementGroupConfig
            {
                GroupId = categoryShow.GroupId,
                Id = categoryShow.GroupId.GetIntHashCode(),
                Achievements = new List<AchievementConfig>()
            };

            var dir = $"Assets/Config/Unity/Achievement";
            Directory.CreateDirectory(dir);
            var fileName = categoryShow.GroupId.Replace("/", "_");

            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{fileName}.asset");
            AssetDatabase.CreateAsset(groupEditor, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            categoryShow.GroupEditor = groupEditor;
            Selection.activeObject = groupEditor;

            this.ShowNotification(new GUIContent($"创建组 '{categoryShow.GroupId}' 成功"));
        }

        public class AchievementGroupShow : ICategoryShow
        {
            [ShowInInspector]
            [PropertyOrder(1)]
            [HideLabel]
            [InlineEditor(InlineEditorModes.FullEditor)]
            public AchievementGroupConfigEditor GroupEditor;

            public string GroupId { get; private set; }
            private AchievementConfigWindow window;

            public AchievementGroupShow(string groupId)
            {
                this.GroupId = groupId;
            }

            public AchievementGroupShow(string groupId, AchievementConfigWindow window)
            {
                this.GroupId = groupId;
                this.window = window;
            }

            [PropertyOrder(0)]
            [Button(ButtonSizes.Large, Name = "删除此组")]
            [ButtonGroup]
            public void DeleteGroup()
            {
                if (EditorUtility.DisplayDialog("警告", $"确定要删除组 '{this.GroupId}' 吗？这将删除该组的所有成就配置！", "确定", "取消"))
                {
                    if (this.GroupEditor != null)
                    {
                        string assetPath = AssetDatabase.GetAssetPath(this.GroupEditor);
                        AssetDatabase.DeleteAsset(assetPath);
                        AssetDatabase.Refresh();

                        if (this.window != null)
                        {
                            this.window.InitializeData();
                            this.window.ForceMenuTreeRebuild();
                            this.window.ShowNotification(new GUIContent("删除成功"));
                        }
                    }
                }
            }
        }
    }
}
