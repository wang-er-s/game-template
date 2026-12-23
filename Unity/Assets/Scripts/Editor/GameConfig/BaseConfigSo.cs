using System;
using System.Collections.Generic;
using System.IO;
using Sirenix.OdinInspector;
using Sirenix.Serialization;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public abstract class BaseConfigSo<T> : SerializedScriptableObject, ISOSelected
    {
        [HideInInspector]
        [SerializeField]
        private CloneChecker cloneChecker;

        [ShowInInspector]
        [OdinSerialize]
        [LabelText("Data")]
        public T ConfigData;

        protected abstract bool AutoGenId { get; }
        protected abstract bool LoadFromFile { get; }
        protected abstract string CachePath { get; }

        public void OnSelected()
        {
            if (this.ConfigData == null)
            {
                this.ConfigData = Activator.CreateInstance<T>();
            }

            if (this.AutoGenId)
            {
                var selfGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(this));
                if (this.cloneChecker == null || this.cloneChecker.IsEmpty())
                {
                    this.cloneChecker = new CloneChecker(selfGuid);
                }

                var id = (long)this.ConfigData.GetValue("Id");
                if (this.cloneChecker.IsClone(selfGuid) || id == 0)
                {
                    this.ConfigData.SetValue("Id", IdGenerater.Instance.GenerateId());
                }
            }
            else
            {
                var id = (long)this.ConfigData.GetValue("Id");
                this.ConfigData.SetValue("Id", id);
            }

            EditorConfigHelper.TriggerAfterDeserialize(this.ConfigData);
        }

        [Button("保存【当前】", ButtonSizes.Large)]
        [ButtonGroup("Save")]
        protected virtual void Save()
        {
            var bytes = File.ReadAllBytes(this.CachePath);
            List<T> dataList = null;
            if (bytes.Length == 0)
            {
                dataList = new List<T>();
            }
            else
            {
                dataList = SerializeHelper.Deserialize<List<T>>(bytes);
                dataList.RemoveAll((data) => (long)data.GetValue("Id") == (long)this.ConfigData.GetValue("Id"));
            }

            EditorConfigHelper.TriggerBeforeSerialize(this.ConfigData);
            dataList.Add(this.ConfigData);
            File.WriteAllBytes(this.CachePath, SerializeHelper.Serialize(dataList));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [ButtonGroup("Save")]
        [Button("保存【所有】", ButtonSizes.Large)]
        protected virtual void SaveAll()
        {
            if (!EditorUtility.DisplayDialog("提示", "确定要保存所有配置吗？", "确定", "取消"))
            {
                return;
            }

            var guids = AssetDatabase.FindAssets($"t:{this.GetType().Name}");
            List<BaseConfigSo<T>> configs = new List<BaseConfigSo<T>>();
            foreach (string guid in guids)
            {
                var item = AssetDatabase.LoadAssetAtPath<BaseConfigSo<T>>(AssetDatabase.GUIDToAssetPath(guid));
                configs.Add(item);
            }

            File.WriteAllBytes(this.CachePath, Array.Empty<byte>());

            foreach (var item in configs)
            {
                item.Save();
            }

            EditorWindow.focusedWindow?.ShowNotification(new GUIContent("保存成功"));
        }

        [ShowIf(nameof(LoadFromFile))]
        [Button("从Json加载配置", ButtonSizes.Large)]
        protected virtual void LoadFromJson(long id)
        {
            if (!EditorUtility.DisplayDialog("提示", "确定要加载Json吗？会覆盖当前的配置", "确定", "取消"))
            {
                return;
            }

            var data = SerializeHelper.Deserialize<List<T>>(File.ReadAllBytes(this.CachePath));
            foreach (T jsonConfig in data)
            {
                if ((long)jsonConfig.GetValue("Id") == id)
                {
                    EditorConfigHelper.TriggerAfterDeserialize(jsonConfig);
                    this.ConfigData = jsonConfig;
                    return;
                }
            }

            Log.Error($"{this.GetType().Name} 不存在 id:{id}");
        }

        protected virtual void OnSoSelected() { }
    }
}