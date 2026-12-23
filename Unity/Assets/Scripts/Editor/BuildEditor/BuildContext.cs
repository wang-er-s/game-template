using System;
using System.IO;
using UnityEditor;

namespace ET
{
    public class BuildContext
    {
        public bool Debug;
        public bool IncrementalBuild;
        private string BuildPath;
        public BuildTarget BuildTarget;
        public BuildTargetGroup BuildTargetGroup;
        public bool IsIl2Cpp;
        public bool BuildAAb;
        public bool BundleEncrypt;
        public string BuildVersion;
        public int BuildVersionCode;

        public BuildContext(BuildTarget buildTarget, bool debug = true, bool incrementalBuild = false, bool isIl2Cpp = true,
            string buildPath = "", bool bundleEncrypt = false, bool aab = false, string buildVersion = "", int buildVersionCode = 0)
        {
            BuildTarget = buildTarget;
            BuildTargetGroup = ToBuildTargetGroup(buildTarget);
            Debug = debug;
            BuildAAb = aab;
            IncrementalBuild = incrementalBuild;
            BuildPath = buildPath;
            IsIl2Cpp = isIl2Cpp;
            BundleEncrypt = bundleEncrypt;
            if (string.IsNullOrEmpty(buildPath))
            {
                BuildPath = Path.Combine(ApplicationHelper.ProjectRoot, "Build");
            }
            BuildVersion = buildVersion;
            BuildVersionCode = buildVersionCode;
        }

        private string buildPlayerPath;

        public string BuildPlayerPath
        {
            get
            {
                if (string.IsNullOrEmpty(buildPlayerPath))
                {
                    string timeStr = DateTime.Now.ToString("(MM.d_HH.mm)");
                    var debugStr = Debug ? "debug" : "release";
                    var byteStr = IsIl2Cpp ? "64" : "32";
                    string argStr = $"({debugStr}_{byteStr})";
                    buildPlayerPath = Path.Combine(BuildPath, GlobalConfig.Load<RuntimeConfig>().CDNVersion, $"{timeStr}_{argStr}");
                }

                return buildPlayerPath;
            }
        }

        public string BuildAbPath
        {
            get { return Path.Combine(GlobalConfig.Load<RuntimeConfig>().CDNVersion, "AssetBundleCache"); }
        }

        private static BuildTargetGroup ToBuildTargetGroup(BuildTarget self)
        {
            switch (self)
            {
                case BuildTarget.StandaloneOSX:
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                case BuildTarget.StandaloneLinux64:
                    return BuildTargetGroup.Standalone;

                case BuildTarget.iOS: return BuildTargetGroup.iOS;
                case BuildTarget.Android: return BuildTargetGroup.Android;
                case BuildTarget.WebGL: return BuildTargetGroup.WebGL;
                case BuildTarget.WSAPlayer: return BuildTargetGroup.WSA;
                case BuildTarget.PS4: return BuildTargetGroup.PS4;
                case BuildTarget.XboxOne: return BuildTargetGroup.XboxOne;
                case BuildTarget.tvOS: return BuildTargetGroup.tvOS;
                case BuildTarget.Switch: return BuildTargetGroup.Switch;
            }

            return BuildTargetGroup.Standalone;
        }
    }
}