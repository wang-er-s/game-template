using System.Collections.Generic;
using System.Reflection;
using System;

namespace ET
{
    public class CodeTypes: Singleton<CodeTypes>, ISingletonAwake<Assembly[]>
    {
        private readonly Dictionary<string, Type> allTypes = new();
        private readonly UnOrderMultiMapSet<Type, Type> types = new();
        private readonly Dictionary<Type, Dictionary<Type, object>> attrType2ObjType2Attribute = new();
        
        public void Awake(Assembly[] assemblies)
        {
            Dictionary<string, Type> addTypes = AssemblyHelper.GetAssemblyTypes(assemblies);
            foreach ((string fullName, Type type) in addTypes)
            {
                this.allTypes[fullName] = type;
                
                if (type.IsAbstract)
                {
                    continue;
                }
                
                // 记录所有的有BaseAttribute标记的的类型
                object[] objects = type.GetCustomAttributes(typeof(BaseAttribute), true);

                foreach (object o in objects)
                {
                    var attrType = o.GetType();
                    if (!this.attrType2ObjType2Attribute.TryGetValue(attrType, out var outDict))
                    {
                        outDict = new Dictionary<Type, object>();
                        this.attrType2ObjType2Attribute[attrType] = outDict;
                    }
                    outDict[type] = o;

                    this.types.Add(attrType, type);
                }
            }
        }

        public HashSet<Type> GetTypes(Type systemAttributeType)
        {
            if (!this.types.ContainsKey(systemAttributeType))
            {
                return new HashSet<Type>();
            }

            return this.types[systemAttributeType];
        }

        public Dictionary<string, Type> GetTypes()
        {
            return allTypes;
        }

        public T GetAttribute<T>(Type type) where T : BaseAttribute
        {
            if (this.attrType2ObjType2Attribute.TryGetValue(typeof(T), out var outDict))
            {
                if (outDict.TryGetValue(type, out var attribute))
                {
                    return (T) attribute;
                }
            }

            return null;
        }

        public Dictionary<Type, object> GetTypesAnAttributeByAttributeType(Type attributeType)
        {
            this.attrType2ObjType2Attribute.TryGetValue(attributeType, out var outDict);
            return outDict;
        }

        public Type GetType(string typeName, bool error = false)
        {
            if (this.allTypes.TryGetValue(typeName, out var type))
            {
                return type;
            }
            if (error)
                Log.Error($"没有找到这个类型: + {typeName}");
            return null;
        }
    }
}