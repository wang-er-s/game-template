using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public class BuildHybridClrNode : IBuildTask
    {
        public IAsyncResult<string> Run(BuildContext context)
        {
            AsyncResult<string> result = AsyncResult<string>.Create(isFromPool: false);
            result.SetResult();
            return result;
            // // if (!context.IsIl2Cpp)
            // {
            //     HybridCLRSettings.Instance.enable = false;
            //     HybridCLRSettings.Save();
            //     Debug.Log("关闭了HybridCLR");
            //     result.SetResult(String.Empty);
            //     return result;
            // }
            //
            // HybridCLRSettings.Instance.enable = true;
            // HybridCLRSettings.Save();
            // var settings = HybridCLRSettings.Instance;

            // EditorApplication.ExecuteMenuItem("HybridCLR/Generate/All");
            // var runtimeConfig = ConfigBase.Load<FrameworkRuntimeConfig>().hotfixConfig;
            // var aotCs = File.ReadAllText(Path.Combine(ApplicationHelper.AssetsRoot, settings.outputAOTGenericReferenceFile));
            // var match = Regex.Match(aotCs, @"new List<string>[\w\W]*?\{([\w\W]*?)\}");
            // var matchs = Regex.Matches(match.Groups[1].Value, @"""([\w\W]*?)\""");
            // StringBuilder aotdll = new StringBuilder();
            // foreach (Match match1 in matchs)
            // {
            //     var dllName = match1.Groups[1].Value;
            //     aotdll.Append(dllName);
            //     aotdll.Append('|');
            //     var targetPath = Path.Combine(runtimeConfig.DllGenPath, dllName + ".bytes");
            //     if (File.Exists(targetPath))
            //         File.Delete(targetPath);
            //     File.Copy(Path.Combine(settings.strippedAOTDllOutputRootDir, context.BuildTarget.ToString(), dllName),
            //         targetPath);
            // }
            //
            // File.WriteAllText(ConfigBase.Load<FrameworkRuntimeConfig>().hotfixConfig.AOTGenericFile, aotdll.ToString());
            // var hotfixDllTargetPath = Path.Combine(runtimeConfig.DllGenPath, $"{runtimeConfig.DllName}.dll.bytes");
            // if (File.Exists(hotfixDllTargetPath))
            // {
            //     File.Delete(hotfixDllTargetPath);
            // }
            // File.Copy(Path.Combine(settings.hotUpdateDllCompileOutputRootDir, context.BuildTarget.ToString(), runtimeConfig.DllName + ".dll"),
            //     hotfixDllTargetPath);
            // result.SetResult(String.Empty);
            // return result;
        }

        public void AfterTask(BuildContext context)
        {
        }
    }
}