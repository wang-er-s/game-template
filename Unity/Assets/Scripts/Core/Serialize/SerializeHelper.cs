using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using CatJson;
using Nino.Core;

namespace ET
{
    public static class SerializeHelper
    {
        [StaticField]
        static JsonParser formatJson = new JsonParser() { IsFormat = true };
        [StaticField]
        static JsonParser noFormatJson = new JsonParser() { IsFormat = false };
        public static string ToJson<T>(T obj, bool format = false)
        {
            if (obj is ISupportInitialize supportInitialize)
            {
                supportInitialize.BeginInit();
            }

            return format ? formatJson.ToJson(obj) : noFormatJson .ToJson(obj);
        }
        
        public static T FromJson<T>(string str)
        {
            try
            {
                return noFormatJson.ParseJson<T>(str);
            }
            catch (Exception e)
            {
                throw new Exception($"{e}");
            }
        }

        public static object FromJson(Type type, string str)
        {
            return noFormatJson.ParseJson(str, type);
        }

        public static byte[] Serialize(object obj)
        {
            if (obj is ISupportInitialize supportInitialize)
            {
                supportInitialize.BeginInit();
            }

            return NinoSerializer.SerializeBoxed(obj, obj?.GetType() ?? typeof(object));
        }

        public static object Deserialize(Type type, byte[] bytes)
        {
            try
            {
                ReadOnlySpan<byte> span = bytes.AsSpan();
                return NinoDeserializer.DeserializeBoxed(span, type);
            }
            catch (Exception e)
            {
                throw new Exception($"from bson error: {type.FullName} {bytes.Length}", e);
            }
        }

        public static T Deserialize<T>(byte[] bytes)
        {
            try
            {
                return NinoDeserializer.Deserialize<T>(bytes);
            }
            catch (Exception e)
            {
                throw new Exception($"from bson error: {typeof(T).FullName} {bytes.Length}", e);
            }
        }

        public static T Clone<T>(T t)
        {
            return Deserialize<T>(Serialize(t));
        }
    }
}