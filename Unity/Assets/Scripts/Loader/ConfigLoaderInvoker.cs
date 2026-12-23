using Luban;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ET
{
    [Invoke]
    public class GetAllConfigBytes : AInvokeHandler<ConfigLoader.GetAllConfigBytes, ETTask<Dictionary<Type, byte[]>>>
    {
        public override async ETTask<Dictionary<Type, byte[]>> Handle(ConfigLoader.GetAllConfigBytes args)
        {
            Dictionary<Type, byte[]> output = new Dictionary<Type, byte[]>();
            HashSet<Type> configTypes = CodeTypes.Instance.GetTypes(typeof(ConfigAttribute));

            if (Define.IsEditor)
            {
                foreach (Type configType in configTypes)
                {
                    string configFilePath = $"Assets/Res/Config/CustomConfig/{configType.Name}.bytes";
                    if (File.Exists(configFilePath))
                    {
                        output[configType] = await File.ReadAllBytesAsync(configFilePath);
                    }
                    else
                    {
                        configFilePath = $"Assets/Res/Config/{configType.Name}.bytes";
                        if (File.Exists(configFilePath))
                        {
                            output[configType] = await File.ReadAllBytesAsync(configFilePath);
                        }
                        else
                        {
                            Log.Error($"找不到文件 {configFilePath}");
                        }
                    }
                }
            }
            else
            {
                foreach (Type type in configTypes)
                {
                    TextAsset v = await ResourcesComponent.Instance.LoadAssetAsync<TextAsset>(type.Name);
                    if (v == null)
                    {
                        Log.Error($"找不到配置资源 {type.Name}");
                        continue;
                    }
                    output[type] = v.bytes;
                }
            }

            return output;
        }
    }

    [Invoke]
    public class GetOneConfigBytes : AInvokeHandler<ConfigLoader.GetOneConfigBytes, ETTask<byte[]>>
    {
        public override async ETTask<byte[]> Handle(ConfigLoader.GetOneConfigBytes args)
        {
            byte[] resul = null;

            if (Define.IsEditor)
            {
                string configFilePath = $"Assets/Res/Config/CustomConfig/{args.ConfigName}.bytes";
                if (File.Exists(configFilePath))
                {
                    resul = File.ReadAllBytes(configFilePath);
                }
                else
                {
                    configFilePath = $"Assets/Res/Config/{args.ConfigName}.bytes";
                    if (File.Exists(configFilePath))
                    {
                        resul = File.ReadAllBytes(configFilePath);
                    }
                    else
                    {
                        Log.Error($"找不到文件 {configFilePath}");
                    }
                }
            }
            else
            {
                TextAsset v = await ResourcesComponent.Instance.LoadAssetAsync<TextAsset>(args.ConfigName);
                if (v == null)
                {
                    Log.Error($"找不到配置资源 {args.ConfigName}");
                    return null;
                }
                resul = v.bytes;
            }

            return resul;
        }
    }

    [Invoke]
    public class GetAllConfigJsons : AInvokeHandler<ConfigLoader.GetAllConfigJsons, ETTask<Dictionary<Type, string>>>
    {
        public override async ETTask<Dictionary<Type, string>> Handle(ConfigLoader.GetAllConfigJsons args)
        {
            Dictionary<Type, string> output = new Dictionary<Type, string>();
            HashSet<Type> configTypes = CodeTypes.Instance.GetTypes(typeof(JsonConfigAttribute));

            if (Define.IsEditor)
            {
                foreach (Type configType in configTypes)
                {
                    string configFilePath = $"Assets/Res/Config/CustomConfig/{configType.Name}.json";
                    if (File.Exists(configFilePath))
                    {
                        output[configType] = File.ReadAllText(configFilePath);
                    }
                    else
                    {
                        configFilePath = $"Assets/Res/Config/{configType.Name}.json";
                        if (File.Exists(configFilePath))
                        {
                            output[configType] = File.ReadAllText(configFilePath);
                        }
                        else
                        {
                            Log.Error($"找不到文件 {configFilePath}");
                        }
                    }
                }
            }
            else
            {
                foreach (Type type in configTypes)
                {
                    TextAsset v = await ResourcesComponent.Instance.LoadAssetAsync<TextAsset>(type.Name);
                    if (v == null)
                    {
                        Log.Error($"找不到配置资源 {type.Name}");
                        continue;
                    }
                    output[type] = v.text;
                }
            }

            return output;
        }
    }
}