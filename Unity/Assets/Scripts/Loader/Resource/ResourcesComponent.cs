using System;
using System.Collections.Generic;
using UnityEngine;
using YooAsset;

namespace ET
{
    /// <summary>
    /// 远端资源地址查询服务类
    /// </summary>
    public class RemoteServices : IRemoteService
    {
        private readonly string _defaultHostServer;
        private readonly string _fallbackHostServer;

        public RemoteServices(string defaultHostServer, string fallbackHostServer)
        {
            _defaultHostServer = defaultHostServer;
            _fallbackHostServer = fallbackHostServer;
        }

        IReadOnlyList<string> IRemoteService.GetRemoteUrls(string fileName)
        {
            return new[] { $"{_defaultHostServer}/{fileName}", $"{_fallbackHostServer}/{fileName}" };
        }
    }

    public class ResourcesComponent : Singleton<ResourcesComponent>, ISingletonAwake
    {
        public const string PackageName = "DefaultPackage";
        private ResourcePackage defaultPackage;
        public void Awake()
        {
            YooAssets.Initialize();
        }

        protected override void Destroy()
        {
            YooAssets.Destroy();
        }

        public async ETTask CreatePackageAsync(string packageName, bool isDefault = false)
        {
            ResourcePackage package = YooAssets.CreatePackage(packageName);
            EPlayMode playMode = GlobalConfig.Load<RuntimeConfig>().EPlayMode;
            InitializePackageOptions options;
            switch (playMode)
            {
                case EPlayMode.EditorSimulateMode:
                {
#if UNITY_EDITOR
                    var buildResult = EditorSimulateBuildInvoker.Build(packageName, (int)EBundleType.VirtualAssetBundle);
                    options = new EditorSimulateModeOptions
                    {
                        EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(buildResult.PackageRootDirectory)
                    };
                    break;
#else
                    throw new PlatformNotSupportedException($"{nameof(EPlayMode.EditorSimulateMode)} is only supported in the Unity Editor.");
#endif
                }
                case EPlayMode.OfflinePlayMode:
                    options = new OfflinePlayModeOptions
                    {
                        BuiltinFileSystemParameters = WithDecryption(FileSystemParameters.CreateDefaultBuiltinFileSystemParameters())
                    };
                    break;
                case EPlayMode.HostPlayMode:
                {
                    string hostServer = GetHostServerURL();
                    options = new HostPlayModeOptions
                    {
                        BuiltinFileSystemParameters = WithDecryption(FileSystemParameters.CreateDefaultBuiltinFileSystemParameters()),
                        CacheFileSystemParameters = WithDecryption(FileSystemParameters.CreateDefaultSandboxFileSystemParameters(
                            new RemoteServices(hostServer, hostServer)))
                    };
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(playMode), playMode, null);
            }

            var initialize = package.InitializePackageAsync(options);
            await initialize;
            if (initialize.Status != EOperationStatus.Succeeded) throw new Exception(initialize.Error);

            var version = package.RequestPackageVersionAsync();
            await version;
            if (version.Status != EOperationStatus.Succeeded) throw new Exception(version.Error);

            var manifest = package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version.PackageVersion, 60));
            await manifest;
            if (manifest.Status != EOperationStatus.Succeeded) throw new Exception(manifest.Error);

            if (isDefault) defaultPackage = package;
        }

        private static FileSystemParameters WithDecryption(FileSystemParameters parameters)
        {
            var decryptor = new FileStreamDecryption();
            parameters.AddParameter(EFileSystemParameter.AssetBundleDecryptor, decryptor);
            parameters.AddParameter(EFileSystemParameter.AssetBundleFallbackDecryptor, decryptor);
            return parameters;
        }

        static string GetHostServerURL()
        {
            //string hostServerIP = "http://10.0.2.2"; //安卓模拟器地址
            string hostServerIP = "http://127.0.0.1";
            string appVersion = "v1.0";

#if UNITY_EDITOR
            if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.Android)
            {
                return $"{hostServerIP}/CDN/Android/{appVersion}";
            }
            else if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.iOS)
            {
                return $"{hostServerIP}/CDN/IPhone/{appVersion}";
            }
            else if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.WebGL)
            {
                return $"{hostServerIP}/CDN/WebGL/{appVersion}";
            }

            return $"{hostServerIP}/CDN/PC/{appVersion}";
#else
            if (Application.platform == RuntimePlatform.Android)
            {
                return $"{hostServerIP}/CDN/Android/{appVersion}";
            }
            else if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                return $"{hostServerIP}/CDN/IPhone/{appVersion}";
            }
            else if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                return $"{hostServerIP}/CDN/WebGL/{appVersion}";
            }

            return $"{hostServerIP}/CDN/PC/{appVersion}";
#endif
        }

        public void DestroyPackage(string packageName)
        {
            ResourcePackage package = YooAssets.GetPackage(packageName);
            package.UnloadUnusedAssetsAsync();
        }

        /// <summary>
        /// 主要用来加载dll config aotdll，因为这时候纤程还没创建，无法使用ResourcesLoaderComponent。
        /// 游戏中的资源应该使用ResourcesLoaderComponent来加载
        /// </summary>
        public async ETTask<T> LoadAssetAsync<T>(string location) where T : UnityEngine.Object
        {
            AssetHandle handle = defaultPackage.LoadAssetAsync<T>(location);
            await handle;
            T t = (T)handle.AssetObject;
            handle.Release();
            return t;
        }

        /// <summary>
        /// 主要用来加载dll config aotdll，因为这时候纤程还没创建，无法使用ResourcesLoaderComponent。
        /// 游戏中的资源应该使用ResourcesLoaderComponent来加载
        /// </summary>
        public async ETTask<Dictionary<string, T>> LoadAllAssetsAsync<T>(string location) where T : UnityEngine.Object
        {
            AllAssetsHandle allAssetsOperationHandle = defaultPackage.LoadAllAssetsAsync<T>(location);
            await allAssetsOperationHandle;
            Dictionary<string, T> dictionary = new Dictionary<string, T>();
            foreach (UnityEngine.Object assetObj in allAssetsOperationHandle.AllAssetObjects)
            {
                T t = assetObj as T;
                dictionary.Add(t.name, t);
            }

            allAssetsOperationHandle.Release();
            return dictionary;
        }
    }
}