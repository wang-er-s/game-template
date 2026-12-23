using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace ET
{
    public class PrepareBuildNode : IBuildTask
    {
        private const string DebugSymbol = "DEBUG";
        private List<IFrameworkPrepareBuild> prepareBuilds;
        private List<IFrameworkPostBuild> postBuilds;
        public IAsyncResult<string> Run(BuildContext context)
        {
            var target = NamedBuildTarget.FromBuildTargetGroup(context.BuildTargetGroup);
            if (!context.IsIl2Cpp)
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
            }
            else
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            }

            var config = GlobalConfig.Load<RuntimeConfig>();
            config.BuildTime = DateTime.Now.ToString("MM-dd HH:mm");
            config.Save();
            EnableDefineSymbols(DebugSymbol, false);
            ChangeRenderApi(context);
            TriggerPreBuild(context);
            AssetDatabase.SaveAssets();
            return AsyncResult<string>.Void();
        }

        private void ChangeRenderApi(BuildContext context)
        {
            if (context.BuildTargetGroup == BuildTargetGroup.Android)
            {
                if (context.Debug)
                {
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new GraphicsDeviceType[]
                        {
                            GraphicsDeviceType.OpenGLES3,
                            GraphicsDeviceType.Vulkan
                        });
                }
                else
                {
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new GraphicsDeviceType[]
                    {
                        GraphicsDeviceType.Vulkan,
                        GraphicsDeviceType.OpenGLES3,
                    });
                }
            }
            else if (context.BuildTargetGroup == BuildTargetGroup.iOS)
            {
                if (context.Debug)
                {
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new GraphicsDeviceType[]
                    {
                        GraphicsDeviceType.OpenGLES3,
                        GraphicsDeviceType.Vulkan
                    });
                }
                else
                {
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new GraphicsDeviceType[]
                    {
                        GraphicsDeviceType.Vulkan,
                        GraphicsDeviceType.OpenGLES3,
                    });
                }
            }
        }

        private void TriggerPreBuild(BuildContext context)
        {
            if (prepareBuilds == null)
            {
                prepareBuilds = new List<IFrameworkPrepareBuild>();
                postBuilds = new List<IFrameworkPostBuild>();
                var assets = Directory.GetFiles(ApplicationHelper.AssetsRoot, "*.asmdef", SearchOption.AllDirectories);
                foreach (string file in assets)
                {
                    var content = File.ReadAllText(file);
                    var regex = Regex.Match(content, "\"name\": \"(.*?)\"");
                    var assemblyName = regex.Groups[1].Value;
                    var assembly = AssemblyManager.GetAssembly(assemblyName);
                    if (assembly == null) continue;
                    foreach (Type type in assembly.GetTypes())
                    {
                        if (!type.IsInterface && typeof(IFrameworkPrepareBuild).IsAssignableFrom(type))
                        {
                            prepareBuilds.Add(Activator.CreateInstance(type) as IFrameworkPrepareBuild);
                        }

                        if (!type.IsInterface && typeof(IFrameworkPostBuild).IsAssignableFrom(type))
                        {
                            postBuilds.Add(Activator.CreateInstance(type) as IFrameworkPostBuild);
                        }
                    }
                }
            }

            foreach (IFrameworkPrepareBuild action in prepareBuilds)
            {
                action.PrepareBuild(context);
            }
        }

        private void TriggerPostBuild(BuildContext context)
        {
            foreach (var action in postBuilds)
            {
                action.PostBuild(context);
            }
        }

        public void AfterTask(BuildContext context)
        {
            // 加上debug宏
            EnableDefineSymbols(DebugSymbol, true);
            TriggerPostBuild(context);
        }

#if ENABLE_VIEW
        [MenuItem("ET/ChangeDefine/Remove ENABLE_VIEW", false, 1)]
        public static void RemoveEnableView()
        {
            EnableDefineSymbols("ENABLE_VIEW", false);
        }
#else
        [MenuItem("ET/ChangeDefine/Add ENABLE_VIEW", false, 1)]
        public static void AddEnableView()
        {
            EnableDefineSymbols("ENABLE_VIEW", true);
        }
#endif

        public static void EnableDefineSymbols(string symbols, bool enable)
        {
            var buildTarget = NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
            PlayerSettings.GetScriptingDefineSymbols(buildTarget, out var definesArr);
            var defines = definesArr.ToList();
            if (enable)
            {
                if (defines.Contains(symbols))
                {
                    return;
                }

                defines.Add(symbols);
            }
            else
            {
                if (!defines.Contains(symbols))
                {
                    return;
                }

                defines.Remove(symbols);
            }

            Debug.Log($"EnableDefineSymbols {symbols} {enable}");
            PlayerSettings.SetScriptingDefineSymbols(buildTarget, defines.ToArray());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}