using System;
using UnityEditor.Build;
using YooAsset;
using YooAsset.Editor;
using BuildReport = UnityEditor.Build.Reporting.BuildReport;

namespace ET
{
    public class BuildAbNode : IBuildTask, IPostprocessBuildWithReport, IPreprocessBuildWithReport
    {
        public IAsyncResult<string> Run(BuildContext context)
        {
            AsyncResult<string> result = AsyncResult<string>.Create(isFromPool: false);
            Build(context, result);
            return result;
        }

        public void AfterTask(BuildContext context)
        {
            OnPostprocessBuild(null);
        }

        private void Build(BuildContext context, IPromise<string> promise)
        {
            var runtimeConfig = GlobalConfig.Load<RuntimeConfig>();
            if (runtimeConfig.EPlayMode == EPlayMode.EditorSimulateMode)
                runtimeConfig.EPlayMode = EPlayMode.OfflinePlayMode;
            runtimeConfig.Save();
            // 构建参数
            var defaultOutputRoot = context.BuildAbPath;
            LegacyBuildParameters buildParameters = new LegacyBuildParameters();
            buildParameters.BuildOutputRoot = defaultOutputRoot;
            buildParameters.BundledFileRoot = BundleBuilderHelper.GetStreamingAssetsRoot();
            buildParameters.BuildPipeline = EBuildPipeline.LegacyBuildPipeline.ToString();
            buildParameters.BuildBundleType = (int)EBundleType.AssetBundle;
            buildParameters.BuildTarget = context.BuildTarget;
            buildParameters.PackageName = ResourcesComponent.PackageName;
            buildParameters.FileNameStyle = EFileNameStyle.BundleName_HashName;
            buildParameters.BundledCopyOption = EBundledCopyOption.ClearAndCopyAll;
            buildParameters.BundledCopyParams = string.Empty;
            buildParameters.PackageVersion = GetBuildPackageVersion();
            buildParameters.EnableSharePackRule = true;
            if (context.BundleEncrypt)
            {
                buildParameters.BundleEncryptor = new FileStreamEncryption();
            }
            buildParameters.VerifyBuildingResult = true;
            buildParameters.CompressOption = ECompressOption.LZ4;

            // 执行构建
            LegacyBuildPipeline pipeline = new LegacyBuildPipeline();
            var buildResult = pipeline.Run(buildParameters, true);
            if (!buildResult.Success)
            {
                promise.SetResult($"{buildResult.FailedTask}\n{buildResult.ErrorInfo}");
            }
            else
            {
                promise.SetResult(String.Empty);
            }
        }

        private string GetBuildPackageVersion()
        {
            int totalMinutes = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
            return DateTime.Now.ToString("yyyy-MM-dd") + "-" + totalMinutes;
        }

        public int callbackOrder { get; }
        public void OnPreprocessBuild(BuildReport report)
        {
            var runtimeConfig = GlobalConfig.Load<RuntimeConfig>();
            if (runtimeConfig.EPlayMode == EPlayMode.EditorSimulateMode)
            {
                runtimeConfig.EPlayMode = EPlayMode.OfflinePlayMode;
            }
            runtimeConfig.Save();
        }

        public void OnPostprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            var runtimeConfig = GlobalConfig.Load<RuntimeConfig>();
            runtimeConfig.EPlayMode = EPlayMode.EditorSimulateMode;
            runtimeConfig.Save();
        }
    }
}