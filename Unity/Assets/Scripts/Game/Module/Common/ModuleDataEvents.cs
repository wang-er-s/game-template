using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using Sirenix.OdinInspector;
#endif

namespace ET
{
    public partial class ModuleDataEvents
    {
#if UNITY_EDITOR
        [StaticField]
        private static Dictionary<string, int> eventName2Id;

        private static void MakeSureInit()
        {
            if (eventName2Id == null || _moduleDataEventNames == null)
            {
                eventName2Id = new();
                _moduleDataEventNames = new();
                var fields = typeof(ModuleDataEvents).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                foreach (var field in fields)
                {
                    var type = Event2Types[field.Name];
                    if (!_moduleDataEventNames.TryGetValue(type, out var list))
                    {
                        list = new();
                        _moduleDataEventNames[type] = list;
                    }

                    list.Add(field.Name.Replace("_", "/"), field.Name);
                    var value = field.GetValue(null);
                    if (value is int intValue)
                    {
                        eventName2Id.Add(field.Name, intValue);
                    }
                }
            }
        }

        public static int EventName2Id(string eventName)
        {
            return eventName2Id[eventName];
        }

        public static string Id2EventName(int id)
        {
            MakeSureInit();
            foreach (var kv in eventName2Id)
            {
                if (kv.Value == id)
                {
                    return kv.Key;
                }
            }

            return null;
        }

        [StaticField]
        private static Dictionary<Type, ValueDropdownList<string>> _moduleDataEventNames;

        public static ValueDropdownList<string> GetModuleDataEventNames(Type type)
        {
            MakeSureInit();
            if (_moduleDataEventNames.TryGetValue(type, out var list))
            {
                return list;
            }

            return new ValueDropdownList<string>();
        }
#endif
    }
}