using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using YooAsset;

namespace ET
{
    [ShowOdinSerializedPropertiesInInspector]
    public class RuntimeConfig : GlobalConfig
    {
        [FoldoutGroup("热更设置", expanded: true)]
        [HideLabel]
        [InlineProperty]
        public HotfixConfig hotfixConfig = new HotfixConfig();

        [LabelText("游戏版本")]
        public string GameVersion = "v1.0";

        public string CDNVersion = "dev";
        public string BuildTime;
        public string HostServerURL;
        public string FallbackHostServerURL;
        public Dictionary<string, string> CustomConfig = new Dictionary<string, string>();
        public EPlayMode EPlayMode = EPlayMode.EditorSimulateMode;
    }

    [Serializable]
    public class HotfixConfig
    {
        [Sirenix.OdinInspector.ReadOnly]
        [LabelText("是否使用热更dll")]
        public bool UseHotFix = true;

        [FolderPath(AbsolutePath = false)]
        [LabelText("Dll生成位置")]
        public string DllGenPath = "Assets/Bundle/Hotfix";

        [LabelText("热更dll名字")] public string DllName = "Game@hotfix";

        public string AOTGenericFile = "Assets/Bundle/Hotfix/AOTGenericFile.txt";
    }
}