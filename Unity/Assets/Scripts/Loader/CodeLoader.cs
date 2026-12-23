using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ET;
using HybridCLR;
using UnityEngine;

namespace ET
{
    public class CodeLoader : Singleton<CodeLoader>, ISingletonAwake
    {
        private Assembly gameAssembly;

        private Dictionary<string, TextAsset> dlls;
        private Dictionary<string, TextAsset> aotDlls;

        public void Awake()
        {
        }

        public async ETTask DownloadAsync()
        {
            if (!Define.IsEditor)
            {
                this.dlls = await ResourcesComponent.Instance.LoadAllAssetsAsync<TextAsset>($"Unity.Game.dll");
                this.aotDlls = await ResourcesComponent.Instance.LoadAllAssetsAsync<TextAsset>($"mscorlib.dll");
            }
        }

        public void Start()
        {
            if (!Define.IsEditor)
            {
                byte[] gameAssBytes = this.dlls["Unity.Game.dll"].bytes;
                byte[] gamePdbBytes = this.dlls.TryGetValue("Unity.Game.pdb", out TextAsset pdbAsset)
                    && pdbAsset != null && pdbAsset.bytes != null && pdbAsset.bytes.Length > 0
                    ? pdbAsset.bytes
                    : null;
                // 如果需要测试，可替换成下面注释的代码直接加载Assets/Res/Code/Unity.Game.dll.bytes，但真正打包时必须使用上面的代码
                //gameAssBytes = File.ReadAllBytes(Path.Combine(Define.CodeDir, "Unity.Game.dll.bytes"));
                //gamePdbBytes = File.ReadAllBytes(Path.Combine(Define.CodeDir, "Unity.Game.pdb.bytes"));

                if (Define.EnableIL2CPP)
                {
                    foreach (var kv in this.aotDlls)
                    {
                        TextAsset textAsset = kv.Value;
                        RuntimeApi.LoadMetadataForAOTAssembly(textAsset.bytes, HomologousImageMode.SuperSet);
                    }
                }

                this.gameAssembly = gamePdbBytes != null
                    ? Assembly.Load(gameAssBytes, gamePdbBytes)
                    : Assembly.Load(gameAssBytes);
            }
            else
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (Assembly ass in assemblies)
                {
                    string name = ass.GetName().Name;
                    if (name == "Unity.Game")
                    {
                        this.gameAssembly = ass;
                        break;
                    }
                }
            }

            World.Instance.AddSingleton<CodeTypes, Assembly[]>(new[]
            {
                typeof(YIUIComponent).Assembly,
                typeof(World).Assembly, typeof(Init).Assembly, this.gameAssembly,
            });

            IStaticMethod start = new StaticMethod(this.gameAssembly, "ET.Entry", "Start");
            start.Run();
        }
    }
}