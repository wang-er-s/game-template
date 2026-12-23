using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ET
{
    public class BuildPlayerNode : IBuildTask
    {
        public IAsyncResult<string> Run(BuildContext context)
        {
            AsyncResult<string> result = AsyncResult<string>.Create(isFromPool: false);
            Directory.CreateDirectory(context.BuildPlayerPath);

            switch (context.BuildTarget)
            {
                case BuildTarget.Android:
                    var buildResult = BuildAndroid(context);
                    if (!string.IsNullOrEmpty(buildResult))
                    {
                        result.SetResult(buildResult);
                        return result;
                    }

                    break;
                case BuildTarget.iOS:
                    throw new Exception("IOS打包还没写");
                case BuildTarget.StandaloneWindows:
                    throw new Exception("Win打包还没写");
            }

            // EditorUtility.OpenWithDefaultApp(context.BuildPlayerPath);
            result.SetResult(String.Empty);
            Debug.Log(context.BuildPlayerPath);
            return result;
        }

        public void AfterTask(BuildContext context)
        {
        }

        private string BuildAndroid(BuildContext context)
        {
            var config = GlobalConfig.Load<EditorConfig>();
            var keyStoreName = config.Android.KeystoreName;
            var keyStorePwd = config.Android.KeystorePwd;
            var keyAliasName = config.Android.KeyAliasName;
            var keyAliasPwd = config.Android.KeyAliasPwd;
            EditorUserBuildSettings.buildAppBundle = context.BuildAAb;
            if (!context.Debug)
            {
#pragma warning disable CS0618 // 类型或成员已过时
                EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
            }
            else
            {
                EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
#pragma warning restore CS0618 // 类型或成员已过时
            }
            PlayerSettings.bundleVersion = context.BuildVersion;
            PlayerSettings.Android.bundleVersionCode = context.BuildVersionCode;
            EditorUserBuildSettings.development = context.Debug;
            PlayerSettings.Android.keystorePass = keyStorePwd;
            PlayerSettings.Android.keyaliasPass = keyAliasPwd;
            PlayerSettings.Android.keystoreName = keyStoreName;
            PlayerSettings.Android.keyaliasName = keyAliasName;
            AssetDatabase.SaveAssets();
            BuildReport build = null;
            var projectName = Regex.Match(PlayerSettings.productName, @"[\w\d]+").Value + "-" + PlayerSettings.bundleVersion + "-" +
                              DateTime.Now.ToString("yyyy-MM-dd") + "-" + DateTime.Now.ToString("HH-mm-ss") +
                              (context.BuildAAb ? ".aab" : ".apk");
            var outPath = Path.Combine(context.BuildPlayerPath, projectName);
            if (context.Debug)
            {
                build = BuildPipeline.BuildPlayer(GetBuildScenes(), outPath,
                    BuildTarget.Android, BuildOptions.Development);
            }
            else
            {
                build = BuildPipeline.BuildPlayer(GetBuildScenes(), outPath,
                    BuildTarget.Android, BuildOptions.None);
            }

            return CheckBuildResult(build, outPath);
        }

        string[] GetBuildScenes()
        {
            List<string> names = new List<string>();
            foreach (EditorBuildSettingsScene e in EditorBuildSettings.scenes)
            {
                if (e == null)
                    continue;
                if (e.enabled)
                    names.Add(e.path);
            }

            if (names.Count <= 0)
                Log.Error("EditorBuildSettings中没有找到场景");
            foreach (var sceneName in names)
            {
                if (string.IsNullOrEmpty(sceneName))
                {
                    Log.Error("Build Settings中的场景有误，检查一下");
                    break;
                }
            }

            return names.ToArray();
        }

        private string CheckBuildResult(BuildReport build, string outPath)
        {
            StringBuilder error = new StringBuilder();
            foreach (var buildStep in build.steps)
            {
                foreach (var buildStepMessage in buildStep.messages)
                {
                    if (buildStepMessage.type == LogType.Error)
                    {
                        error.AppendLine(buildStepMessage.content);
                    }
                }
            }

            if (!string.IsNullOrEmpty(error.ToString()))
            {
                Debug.LogError(error.ToString());
            }

            if (build.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("打包失败");
                return error.ToString();
            }
            else
            {
                EditorUtility.OpenWithDefaultApp(Path.GetDirectoryName(outPath));
                Debug.Log("打包成功" + outPath);
                return string.Empty;
            }
        }
    }
}