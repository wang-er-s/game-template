using System;
using System.Text;

namespace ET
{
    /// <summary>
    /// 文档业务数据校验失败（如未知枚举值、非法空条目）；调用方必须拒绝加载而不是回退默认档。
    /// </summary>
    public sealed class PlayerDocumentDataException : Exception
    {
        public PlayerDocumentDataException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 紧凑二进制格式（TLV）支持的字段值类型标记。
    /// </summary>
    internal enum SaveKind : byte
    {
        I32 = 1, I64 = 2, Bool = 3, Utf8 = 4, Enum32 = 5, LongList = 6,
        LongIntMap = 7, Object = 8, ObjectList = 9,
        IntList = 10, StringList = 11, StringIntMap = 12
    }

    /// <summary>
    /// 紧凑二进制存档的格式版本号、安全上下界与辅助校验工具。
    /// </summary>
    internal static class SaveTlv
    {
        internal const int MaxPayloadBytes = 4 * 1024 * 1024;
        internal const int MaxStringBytes = 65536;
        internal const int MaxCollectionCount = 16384;
        internal const int MaxTotalElements = 65536;
        internal const int MaxFieldsPerObject = 128;
        internal const int MaxDepth = 8;
        internal const int HeaderBytes = 7;

        internal static PlayerDocumentDataException Error(string owner, int tag, string reason)
        {
            return new PlayerDocumentDataException(owner + " tag " + tag + ": " + reason);
        }

        internal static void CheckDepth(string owner, int depth)
        {
            if (depth < 1 || depth > MaxDepth) throw Error(owner, 0, "object depth exceeds limit");
        }

        internal static void AddElements(string owner, int tag, uint count, ref int total)
        {
            if (count > MaxCollectionCount || count > (uint)(MaxTotalElements - total))
                throw Error(owner, tag, "collection budget exceeded");
            total += (int)count;
        }
    }
}
