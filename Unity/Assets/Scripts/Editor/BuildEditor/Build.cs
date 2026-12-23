using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public enum CommandArgsName
    {
        DEBUG,
        PLATFORM,
        BUILDPATH,
        IsIl2Cpp,
        IncrementalBuild,
        MajorVersion,
        AbRoot,
        ResOnline,
        BundleEncrypt,
    }

    public class BuildPackage : OdinEditorWindow
    {
        [MenuItem("ET/打包")]
        public static void Open()
        {
            var window = GetWindow<BuildPackage>();
            window.Init();
            window.Show();
        }

        private string[] buildTarget = new[] { "Android", "StandaloneWindows", "iOS" };

        [LabelText("平台")]
        [ValueDropdown("buildTarget")]
        public string Platform = "Android";

        // [LabelText("是否升级版本")]
        // public bool IsUpVersion;
        [LabelText("版本号")]
        public string bundleVersion;

        [LabelText("code")]
        public int bundleVersionCode;
        [LabelText("是否64位")]
        public bool IsIl2Cpp = true;

        [LabelText("是否aab")]
        [ShowIf("@Platform == buildTarget[0]")]
        public bool BuildAAB = false;

        [LabelText("是否加密bundle")]
        public bool BundleEncrypt = true;

        [LabelText("Debug模式")]
        public bool DebugMode = false;

        [LabelText("增量ab打包")]
        public bool Incremental = true;

        private void Init()
        {
            bundleVersion = EditorPrefs.GetString(nameof(bundleVersion), "1.0.1");
            bundleVersionCode = EditorPrefs.GetInt(nameof(bundleVersionCode), 1);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            EditorPrefs.SetString(nameof(bundleVersion), bundleVersion);
            EditorPrefs.SetInt(nameof(bundleVersionCode), bundleVersionCode);
        }

        [Button(ButtonSizes.Large, Name = "打包")]
        private void BuildAll()
        {
            var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), Platform);
            var context = new BuildContext(target, incrementalBuild: Incremental, bundleEncrypt: BundleEncrypt, isIl2Cpp: IsIl2Cpp, debug: DebugMode, aab: BuildAAB, buildVersion: bundleVersion, buildVersionCode: bundleVersionCode);
            List<IBuildTask> buildTasks = new List<IBuildTask>()
            {
                new PrepareBuildNode(),
                new BuildHybridClrNode(),
                new BuildAbNode(),
                new BuildPlayerNode(),
            };

            RunNodes(buildTasks, context);
        }

        [Button(ButtonSizes.Large, Name = "打包资源")]
        private void BuildAB()
        {
            var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), Platform);
            var context = new BuildContext(target, incrementalBuild: Incremental, bundleEncrypt: BundleEncrypt, isIl2Cpp: IsIl2Cpp, debug: DebugMode);
            List<IBuildTask> buildTasks = new List<IBuildTask>()
            {
                new PrepareBuildNode(),
                new BuildAbNode(),
            };

            RunNodes(buildTasks, context);
        }

        [Button(ButtonSizes.Large, Name = "生成热更代码")]
        private void BuildHybridClr()
        {
            var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), Platform);
            var context = new BuildContext(target, isIl2Cpp: IsIl2Cpp);
            List<IBuildTask> buildTasks = new List<IBuildTask>()
            {
                new PrepareBuildNode(),
                new BuildHybridClrNode(),
            };

            RunNodes(buildTasks, context);
        }

        private async void RunNodes(List<IBuildTask> tasks, BuildContext context)
        {
            string error = String.Empty;
            foreach (var buildTask in tasks)
            {
                try
                {
                    Debug.Log("开始运行" + buildTask.GetType().Name);
                    var result = await buildTask.Run(context);
                    Debug.Log("运行完成" + buildTask.GetType().Name);
                    if (!string.IsNullOrEmpty(result))
                    {
                        error = result;
                        Debug.LogError($"报错了\n{error}");
                        break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                    break;
                }
            }

            foreach (var buildTask in tasks)
            {
                buildTask.AfterTask(context);
            }

            if (!string.IsNullOrEmpty(error))
            {
                throw new BuildException(error);
            }
        }

        private class BuildException : Exception
        {
            public BuildException(string message) : base(message)
            {
            }
        }
    }
}