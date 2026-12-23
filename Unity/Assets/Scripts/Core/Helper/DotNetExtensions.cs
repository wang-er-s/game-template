using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Text;
using System.Collections;
using System.Runtime.CompilerServices;
using Sirenix.OdinInspector;
using Unity.Mathematics;

namespace ET
{
    public static class CommonExtension
    {
        public static bool NearlyEqual(this float f1, float f2, float offset = 0.0001f)
        {
            return Math.Abs(f1 - f2) < offset;
        }
    }

    public static class IEnumerableExtension
    {
        #region Array Extension

        /// <summary>
        /// Fors the each.
        /// </summary>
        /// <returns>The each.</returns>
        /// <param name="selfArray">Self array.</param>
        /// <param name="action">Action.</param>
        /// <typeparam name="T">The 1st type parameter.</typeparam>
        public static IEnumerable<T> ForEach<T>(this IEnumerable<T> selfArray, Action<T> action)
        {
            if (action == null) throw new ArgumentException();
            foreach (var item in selfArray)
            {
                action(item);
            }

            return selfArray;
        }

        public static T GetRandomItem<T>(this T[] arr)
        {
            return arr[UnityEngine.Random.Range(0, arr.Length - 1)];
        }

        public static T First<T>(this T[] arr)
        {
            return arr[0];
        }

        public static T Last<T>(this T[] arr)
        {
            return arr[arr.Length - 1];
        }

        public static bool Contains<T>(this T[] arr, T val) where T : IEquatable<T>
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (EqualityComparer<T>.Default.Equals(arr[i], val))
                    return true;
            }

            return false;
        }

        #endregion

        #region List Extension

        public static T GetRandomItem<T>(this IList<T> list)
        {
            return list[UnityEngine.Random.Range(0, list.Count)];
        }

        public static T GetRandomItem<T>(this IList<T> list, float min, float max)
        {
            if (min > 1 || max > 1) throw new Exception("min max muse less or equal 1");
            int minIndex = (int)(min * list.Count);
            int maxIndex = (int)(max * list.Count);
            return list[UnityEngine.Random.Range(minIndex, maxIndex)];
        }

        public static int GetRandomIndex(this ICollection list)
        {
            return UnityEngine.Random.Range(0, list.Count);
        }

        public static T GetRandomValue<T>(this ICollection<T> collection)
        {
            if (collection.Count <= 0)
            {
                throw new Exception("collection count <= 0");
            }

            var targetIndex = UnityEngine.Random.Range(0, collection.Count);
            int index = 0;
            foreach (var item in collection)
            {
                if (index == targetIndex)
                    return item;
                index++;
            }

            return default;
        }

        public static int GetRandomIndex(this ICollection list, float min, float max)
        {
            if (min > 1 || max > 1) throw new Exception("min max muse less or equal 1");
            int minIndex = (int)(min * list.Count);
            int maxIndex = (int)(max * list.Count);
            return UnityEngine.Random.Range(minIndex, maxIndex);
        }

        public static T Last<T>(this IList<T> list)
        {
            return list[list.Count - 1];
        }

        public static T First<T>(this IList<T> list)
        {
            return list[0];
        }

        public static T RemoveLast<T>(this IList<T> list)
        {
            if (list.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            T result = list.Last();
            list.RemoveAt(list.Count - 1);
            return result;
        }

        public static T RemoveFirst<T>(this IList<T> list)
        {
            if (list.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            T result = list.First();
            list.RemoveAt(0);
            return result;
        }

        public static void RemoveRange<T>(this IList<T> list, in ICollection<T> list2)
        {
            if (list.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            if (list2.Count <= 0) return;
            List<T> tmpList = new List<T>();
            tmpList.AddRange(list2);
            for (int i = 0; i < list.Count; i++)
            {
                int index;
                if ((index = tmpList.IndexOf(list[i])) >= 0)
                {
                    list.RemoveAt(i);
                    tmpList.RemoveAt(index);
                    i--;
                    if (tmpList.Count <= 0)
                        return;
                }
            }
        }

        public static void Swap<T>(this IList<T> list, int i, int j)
        {
            if (list.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            var temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }

        public static void RandomSort<T>(this IList<T> list)
        {
            if (list.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = UnityEngine.Random.Range(0, n + 1);
                list.Swap(k, n);
            }
        }

        /// <summary>
        /// 根据权值来获取索引
        /// </summary>
        /// <param name="powers"></param>
        /// <returns></returns>
        public static int GetRandomWithPower(this List<int> powers)
        {
            var sum = 0;
            foreach (var power in powers)
            {
                sum += power;
            }

            var randomNum = UnityEngine.Random.Range(0, sum);
            var currentSum = 0;
            for (var i = 0; i < powers.Count; i++)
            {
                var nextSum = currentSum + powers[i];
                if (randomNum >= currentSum && randomNum <= nextSum)
                {
                    return i;
                }

                currentSum = nextSum;
            }

            Debug.LogError("权值范围计算错误！");
            return -1;
        }

        /// <summary>
        /// 拷贝到
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="from"></param>
        /// <param name="to"></param>
        /// <param name="begin"></param>
        /// <param name="end">不包含end</param>
        public static void CopyTo<T>(this IList<T> from, ref List<T> to, int begin = 0, int end = -1)
        {
            if (begin < 0) begin = 0;
            else if (begin >= from.Count) begin = from.Count;
            int endIndex = 0;
            if (end == -1) endIndex = from.Count;
            else if (end > from.Count) endIndex = from.Count;
            else endIndex = end;
            to = new List<T>(endIndex - begin);
            for (var i = begin; i < endIndex; i++)
            {
                to.Add(from[i]);
            }
        }

        public static void CopyTo<TBase, TChild>(this List<TChild> from, ref List<TBase> to, int begin = 0,
        int end = -1)
                where TBase : class where TChild : TBase
        {
            if (begin < 0) begin = 0;
            else if (begin >= from.Count) begin = from.Count;
            int endIndex = 0;
            if (end == -1) endIndex = from.Count;
            else if (end > from.Count) endIndex = from.Count;
            else endIndex = end;
            to = new List<TBase>(endIndex - begin);
            for (var i = begin; i < endIndex; i++)
            {
                to.Add(from[i]);
            }
        }

        /// <summary>
        /// 尝试获取，如果没有该数则返回null
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="selfList"></param>
        /// <param name="index"></param>
        /// <returns></returns>
        public static bool TryGet<T>(this IList<T> selfList, int index, out T val)
        {
            val = default;
            if (selfList.Count > index)
            {
                val = selfList[index];
                return true;
            }

            return false;
        }

        public static bool TryRemove<T>(this IList<T> self, T value)
        {
            if (self.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            var index = self.IndexOf(value);
            if (index == -1) return false;
            self.RemoveAt(index);
            return true;
        }

        public static bool TryAddSingle<T>(this IList<T> selfList, T value)
        {
            if (selfList.IsReadOnly)
            {
                throw new Exception("readonly list can not modify");
            }

            if (!selfList.Contains(value))
            {
                selfList.Add(value);
                return true;
            }

            return false;
        }

        #endregion
    }

    /// <summary>
    /// 各种文件的读写复制操作,主要是对System.IO的一些封装
    /// </summary>
    public static class IOExtension
    {

        public static void CopyTo(this DirectoryInfo srcPath, string destPath)
        {
            Directory.CreateDirectory(destPath);
            foreach (var srcInfo in srcPath.GetDirectories("*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory($"{destPath}{srcInfo.FullName[srcPath.FullName.Length..]}");
            }

            foreach (var srcInfo in srcPath.GetFiles("*", SearchOption.AllDirectories))
            {
                File.Copy(srcInfo.FullName, $"{destPath}{srcInfo.FullName[srcPath.FullName.Length..]}", true);
            }
        }

        /// <summary>
        /// 根据文件夹路径获取文件夹下所有的文件
        /// </summary>
        /// <param name="dirABSPath"></param>
        /// <param name="isRecursive"></param>
        /// <param name="pattern"></param>
        /// <param name="filter">true会被剔除</param>
        /// <returns></returns>
        public static List<string> DirGetSubFiles(this string dirABSPath, bool isRecursive = true, string pattern = "*",
        Func<string, bool> filter = null)
        {
            var pathList = new List<string>();
            var di = new DirectoryInfo(dirABSPath);
            if (!di.Exists)
            {
                return pathList;
            }

            pathList.AddRange(di
                    .GetFiles(pattern, isRecursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                    .Select((f) => f.FullName));
            if (filter != null)
            {
                for (int i = 0; i < pathList.Count; i++)
                {
                    if (filter(pathList[i]))
                    {
                        pathList.RemoveAt(i);
                        i--;
                    }
                }
            }

            return pathList;
        }

        /// <summary>
        /// 根据文件夹路径获取文件夹下所有文件夹
        /// </summary>
        /// <param name="dirABSPath"></param>
        /// <param name="isRecursive"></param>
        /// <param name="pattern"></param>
        /// <param name="filter">true会被剔除</param>
        /// <returns></returns>
        public static List<string> DirGetSubDirs(this string dirABSPath, bool isRecursive = true, string pattern = "*",
        Func<string, bool> filter = null)
        {
            var pathList = new List<string>();
            var di = new DirectoryInfo(dirABSPath);
            if (!di.Exists)
            {
                return pathList;
            }

            var dirs = di.GetDirectories(pattern, isRecursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
            pathList.AddRange(dirs.Select((dir) => dir.FullName));
            if (filter != null)
            {
                for (int i = 0; i < pathList.Count; i++)
                {
                    if (filter(pathList[i]))
                    {
                        pathList.RemoveAt(i);
                        i--;
                    }
                }
            }

            return pathList;
        }
    }

    public static class OOPExtension
    {
        private interface ExampleInterface
        {
        }

        /// <summary>
        /// Determines whether the type implements the specified interface
        /// and is not an interface itself.
        /// </summary>
        /// <returns><c>true</c>, if interface was implementsed, <c>false</c> otherwise.</returns>
        /// <param name="type">Type.</param>
        /// <typeparam name="T">The 1st type parameter.</typeparam>
        public static bool ImplementsInterface<T>(this Type type)
        {
            return !type.IsInterface && type.GetInterfaces().Contains(typeof(T));
        }
    }

    public class AssemblyManager
    {
        /// <summary>
        /// 编辑器默认的程序集Assembly-CSharp.dll
        /// </summary>
        [StaticField]
        private static Assembly defaultCSharpAssembly;

        /// <summary>
        /// 程序集缓存
        /// </summary>
        [StaticField]
        private static Dictionary<string, Assembly> assemblyCache = new Dictionary<string, Assembly>();


        /// <summary>
        /// 获取编辑器默认的程序集Assembly-CSharp.dll
        /// </summary>
        public static Assembly DefaultCSharpAssembly
        {
            get
            {
                //如果已经找到，直接返回
                if (defaultCSharpAssembly != null)
                    return defaultCSharpAssembly;

                //从当前加载的程序包中寻找，如果找到，则直接记录并返回
                var assems = AppDomain.CurrentDomain.GetAssemblies();
                foreach (var assem in assems)
                {
                    //所有本地代码都编译到Assembly-CSharp中
                    if (assem.GetName().Name == "Assembly-CSharp")
                    {
                        //保存到列表并返回
                        defaultCSharpAssembly = assem;
                        break;
                    }
                }

                return defaultCSharpAssembly;
            }
        }

        /// <summary>
        /// 获取Assembly
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        public static Assembly GetAssembly(string name)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.FullName.StartsWith("JetBrains")) continue;
                if (assembly.GetName().Name.Equals(name))
                {
                    return assembly;
                }
            }

            return null;
        }

        /// <summary>
        /// 根据名称获取程序集中的类型
        /// </summary>
        /// <param name="assembly">程序集名称，例如：SSJJ，Start</param>
        /// <param name="typeName">类型名称，必须包含完整的命名空间，例如：SSJJ.Render.BulletRail</param>
        /// <returns>类型</returns>
        public static Type GetAssemblyType(string assembly, string typeName)
        {
            Type t;
            if (Application.platform == RuntimePlatform.Android || Application.isEditor)
                t = GetAssembly(assembly).GetType(typeName);
            //其他平台使用默认程序集中的类型
            else
                t = DefaultCSharpAssembly.GetType(typeName);
            return t;
        }

    }

    public static class ReflectionExtension
    {

        public static bool IsOverride(this MethodInfo methodInfo)
        {
            return (methodInfo.GetBaseDefinition().DeclaringType != methodInfo.DeclaringType);
        }

        /// <summary>
        /// 获取第一个特性
        /// </summary>
        public static T GetFirstAttribute<T>(this Type type, bool inherit) where T : Attribute
        {
            var attrs = (T[])type.GetCustomAttributes(typeof(T), inherit);
            if (attrs != null && attrs.Length > 0)
                return attrs[0];
            return null;
        }

#if UNITY_EDITOR
        public static void SetValue(this object obj, string fieldName, object value)
        {
            bool hasField = false;
            var type = obj.GetType();
            FieldInfo field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(obj, value);
                hasField = true;
            }
            
            PropertyInfo property = type.GetProperty(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(obj, value, null);
                hasField = true;
            }
            
            if (!hasField)
            {
                Log.Error($"{obj.GetType().Name} 不存在字段:{fieldName}");
            }
        }
        
        public static object GetValue(this object obj, string fieldName)
        {
            var type = obj.GetType();
            FieldInfo field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                return field.GetValue(obj);
            }
            
            PropertyInfo property = type.GetProperty(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanRead)
            {
                return property.GetValue(obj, null);
            }

            Log.Error($"{obj.GetType().Name} 不存在字段:{fieldName}");
            return null;
        }
#endif
    }


    public static class StringExtension
    {
        public static string UppercaseFirst(this string str)
        {
            return char.ToUpper(str[0]) + str.Substring(1);
        }

        public static string LowercaseFirst(this string str)
        {
            return char.ToLower(str[0]) + str.Substring(1);
        }

        public static string ToCSV(this string[] values)
        {
            return string.Join(", ",
                values.Where(value => !string.IsNullOrEmpty(value)).Select(value => value.Trim()).ToArray());
        }

        public static string[] ArrayFromCSV(this string values)
        {
            return values.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(value => value.Trim())
                    .ToArray();
        }

        public static bool IsStruct(this Type type)
        {
            return type.IsValueType && !type.IsPrimitive && !type.IsEnum;
        }


        /// <summary>
        /// 替换第一个匹配值
        /// </summary>
        /// <param name="input"></param>
        /// <param name="oldValue"></param>
        /// <param name="newValue"></param>
        /// <param name="startAt"></param>
        /// <returns></returns>
        public static string ReplaceFirst(this string input, string oldValue, string newValue, int startAt = 0)
        {
            var index = input.IndexOf(oldValue, startAt, StringComparison.Ordinal);
            if (index < 0)
            {
                return input;
            }

            return (input.Substring(0, index) + newValue + input.Substring(index + oldValue.Length));
        }

        /// <summary>
        /// 是否存在中文字符
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public static bool HasChinese(this string input)
        {
            return Regex.IsMatch(input, @"[\u4e00-\u9fa5]");
        }

        /// <summary>
        /// 将一系列的对象转换为字符串并且以符号分割
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="source"></param>
        /// <param name="sp"></param>
        /// <returns></returns>
        public static string Join<T>(this IEnumerable<T> source, string sp)
        {
            var result = new StringBuilder();
            var first = true;
            foreach (T item in source)
            {
                if (first)
                {
                    first = false;
                    result.Append(item);
                }
                else
                {
                    result.Append(sp).Append(item);
                }
            }

            return result.ToString();
        }

        public static bool IsNullOrEmpty(this string str)
        {
            return string.IsNullOrEmpty(str);
        }
    }

    public static class MathematicsExtension
    {
        public static bool NearEqual(this float3 self, float3 other)
        {
            return self.x.NearlyEqual(other.x) && self.y.NearlyEqual(other.y) && self.z.NearlyEqual(other.z);
        }

        public static bool NearEqual(this float2 self, float2 other)
        {
            return self.x.NearlyEqual(other.x) && self.y.NearlyEqual(other.y);
        }
    }

    public static class EnumExtension
    {

        public static string GetLabel(this Enum value)
        {
            Type type = value.GetType();
            string name = Enum.GetName(type, value);
            if (name == null) return null;
            FieldInfo field = type.GetField(name);
            if (Attribute.GetCustomAttribute(field, typeof(LabelTextAttribute)) is LabelTextAttribute labelTextAttribute)
                return labelTextAttribute.Text;
            return name;
        }

        public static bool Contains(this int self, int other)
        {
            return (self & other) > 0;
        }

        public static int AddFlag(this int self, int other)
        {
            return self | other;
        }

        public static int RemoveFlag(this int self, int other)
        {
            return self & ~other;
        }

        public static bool Contains(this long self, long other)
        {
            return (self & other) > 0;
        }

        public static long AddFlag(this long self, long other)
        {
            return self | other;
        }

        public static long RemoveFlag(this long self, long other)
        {
            return self & ~other;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Contains<TEnum>(this TEnum lhs, TEnum rhs) where TEnum : unmanaged, Enum
        {
            unsafe
            {
                switch (sizeof(TEnum))
                {
                    case 1:
                        return (*(byte*)(&lhs) & *(byte*)(&rhs)) > 0;
                    case 2:
                        return (*(ushort*)(&lhs) & *(ushort*)(&rhs)) > 0;
                    case 4:
                        return (*(uint*)(&lhs) & *(uint*)(&rhs)) > 0;
                    case 8:
                        return (*(ulong*)(&lhs) & *(ulong*)(&rhs)) > 0;
                    default:
                        throw new Exception("Size does not match a known Enum backing type.");
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TEnum AddFlag<TEnum>(this TEnum lhs, TEnum rhs) where TEnum : unmanaged, Enum
        {
            unsafe
            {
                switch (sizeof(TEnum))
                {
                    case 1:
                        var result0 = (ulong)(*(byte*)&lhs | *(byte*)&rhs);
                        return Unsafe.As<ulong, TEnum>(ref result0);
                    case 2:
                        var result1 = (ulong)(*(ushort*)(&lhs) | *(ushort*)(&rhs));
                        return Unsafe.As<ulong, TEnum>(ref result1);
                    case 4:
                        var result2 = *(uint*)&lhs | *(uint*)&rhs;
                        return Unsafe.As<uint, TEnum>(ref result2);
                    case 8:
                        var result3 = *(ulong*)&lhs | *(ulong*)&rhs;
                        return Unsafe.As<ulong, TEnum>(ref result3);
                    default:
                        throw new Exception("Size does not match a known Enum backing type.");
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TEnum RemoveFlag<TEnum>(this TEnum lhs, TEnum rhs) where TEnum : unmanaged, Enum
        {
            unsafe
            {
                switch (sizeof(TEnum))
                {
                    case 1:
                        var result0 = (ulong)(*(byte*)(&lhs) & ~*(byte*)(&rhs));
                        return Unsafe.As<ulong, TEnum>(ref result0);
                    case 2:
                        var result1 = (ulong)(*(ushort*)(&lhs) & ~*(ushort*)(&rhs));
                        return Unsafe.As<ulong, TEnum>(ref result1);
                    case 4:
                        var result2 = *(uint*)(&lhs) & ~*(uint*)(&rhs);
                        return Unsafe.As<uint, TEnum>(ref result2);
                    case 8:
                        var result3 = (*(ulong*)(&lhs) & ~*(ulong*)(&rhs));
                        return Unsafe.As<ulong, TEnum>(ref result3);
                    default:
                        throw new Exception("Size does not match a known Enum backing type.");
                }
            }
        }
    }
}