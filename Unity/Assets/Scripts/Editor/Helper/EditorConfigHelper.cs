using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sirenix.OdinInspector;

namespace ET
{
    /// <summary>
    /// 基于引用相等性的比较器
    /// </summary>
    public class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();

        public new bool Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }

    public static class EditorConfigHelper
    {
        private const int MAX_RECURSION_DEPTH = 500; // 最大递归深度

        public static void TriggerAfterDeserialize(object obj)
        {
            var processedObjects = new HashSet<object>(ReferenceEqualityComparer.Instance);
            TriggerAfterDeserialize(obj, 0, "root", processedObjects);
        }

        private static void TriggerAfterDeserialize(object obj, int depth, string fieldPath, HashSet<object> processedObjects)
        {
            if (obj == null) return;
            if (!IsCustomType(obj.GetType())) return;

            // 检查是否已经处理过此对象（避免循环引用）
            if (processedObjects.Contains(obj))
            {
                return;
            }

            // 将当前对象加入已处理集合
            processedObjects.Add(obj);

            // 检查递归深度
            if (depth > MAX_RECURSION_DEPTH)
            {
                throw new InvalidOperationException($"递归深度超过最大限制 {MAX_RECURSION_DEPTH}，字段路径: {fieldPath}");
            }

            var members = obj.GetType().GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (MemberInfo member in members)
            {
                object val = null;
                string memberName = member.Name;
                string currentPath = $"{fieldPath}.{memberName}";

                if (member is PropertyInfo propertyInfo)
                {
                    val = propertyInfo.GetValue(obj);
                }
                else if (member is FieldInfo fieldInfo)
                {
                    val = fieldInfo.GetValue(obj);
                }

                if (val == null) continue;

                if (val is IList list)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        TriggerAfterDeserialize(list[i], depth + 1, $"{currentPath}[{i}]", processedObjects);
                    }
                }

                if (val is IDictionary dic)
                {
                    foreach (var key in dic.Keys)
                    {
                        TriggerAfterDeserialize(key, depth + 1, $"{currentPath}.Key[{key}]", processedObjects);
                    }

                    foreach (var value in dic.Values)
                    {
                        TriggerAfterDeserialize(value, depth + 1, $"{currentPath}.Value", processedObjects);
                    }
                }

                TriggerAfterDeserialize(val, depth + 1, currentPath, processedObjects);
            }

            if (obj is IEditorConfigSerializable config)
            {
                config.OnAfterDeserialize();
            }
        }

        public static void TriggerBeforeSerialize(object obj)
        {
            var processedObjects = new HashSet<object>(ReferenceEqualityComparer.Instance);
            TriggerBeforeSerialize(obj, 0, "root", processedObjects);
        }

        private static void TriggerBeforeSerialize(object obj, int depth, string fieldPath, HashSet<object> processedObjects)
        {
            if (obj == null) return;
            if (!IsCustomType(obj.GetType())) return;

            // 检查是否已经处理过此对象（避免循环引用）
            if (processedObjects.Contains(obj))
            {
                return;
            }

            // 将当前对象加入已处理集合
            processedObjects.Add(obj);

            // 检查递归深度
            if (depth > MAX_RECURSION_DEPTH)
            {
                throw new InvalidOperationException($"递归深度超过最大限制 {MAX_RECURSION_DEPTH}，字段路径: {fieldPath}");
            }

            var members = obj.GetType().GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (MemberInfo member in members)
            {
                object val = null;
                string memberName = member.Name;
                string currentPath = $"{fieldPath}.{memberName}";

                if (member is PropertyInfo propertyInfo)
                {
                    val = propertyInfo.GetValue(obj);
                }
                else if (member is FieldInfo fieldInfo)
                {
                    val = fieldInfo.GetValue(obj);
                }

                if (val == null) continue;

                if (val is IList list)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        TriggerBeforeSerialize(list[i], depth + 1, $"{currentPath}[{i}]", processedObjects);
                    }
                }

                if (val is IDictionary dic)
                {
                    foreach (var key in dic.Keys)
                    {
                        TriggerBeforeSerialize(key, depth + 1, $"{currentPath}.Key[{key}]", processedObjects);
                    }

                    foreach (var value in dic.Values)
                    {
                        TriggerBeforeSerialize(value, depth + 1, $"{currentPath}.Value", processedObjects);
                    }
                }

                TriggerBeforeSerialize(val, depth + 1, currentPath, processedObjects);
            }

            if (obj is IEditorConfigSerializable config)
            {
                config.OnBeforeSerialize();
            }
        }

        // 内置类型集合
        static readonly List<Type> BuiltInTypes = new List<Type>()
        {
            typeof(bool), typeof(byte), typeof(sbyte), typeof(char), typeof(short),
            typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong),
            typeof(float), typeof(double), typeof(decimal), typeof(string), typeof(object),
            typeof(IntPtr), typeof(UIntPtr)
        };

        static bool IsCustomType(Type type)
        {
            return !BuiltInTypes.Contains(type) && !type.IsPrimitive && !type.IsEnum &&
                    !type.IsGenericType && type.Namespace.Contains("ET");
        }

        public static string GetLabelText(Type type)
        {
            var label = type.GetCustomAttribute<LabelTextAttribute>(true);
            string path = label == null ? $"{type.Name}" : label.Text;
            return path;
        }

        public static string GetLabelText(object obj)
        {
            var type = obj.GetType();
            return GetLabelText(type);
        }
    }
}