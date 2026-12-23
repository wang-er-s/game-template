using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace ET
{
    /// <summary>
    /// 有界紧凑二进制（TLV）编码器，按编号顺序写入字段并在超出容量上限时提前拒绝。
    /// </summary>
    internal sealed class SaveTlvWriter
    {
        private byte[] bytes = new byte[256];
        private readonly string owner;
        private readonly UTF8Encoding utf8 = new UTF8Encoding(false, true);
        private int position;
        private int lastTag;
        private int fieldCount;
        private int totalElements;

        internal SaveTlvWriter(string owner) { this.owner = owner; }

        private void Reserve(int needed, int tag)
        {
            if (needed < 0 || needed > SaveTlv.MaxPayloadBytes - this.position)
                throw SaveTlv.Error(this.owner, tag, "payload exceeds limit");
            int required = this.position + needed;
            if (required <= this.bytes.Length) return;
            int capacity = Math.Min(SaveTlv.MaxPayloadBytes, Math.Max(required, this.bytes.Length * 2));
            Array.Resize(ref this.bytes, capacity);
        }

        internal int BeginField(int tag, SaveKind kind)
        {
            if (tag <= this.lastTag || tag > ushort.MaxValue) throw SaveTlv.Error(this.owner, tag, "tags must increase from 1");
            if (++this.fieldCount > SaveTlv.MaxFieldsPerObject) throw SaveTlv.Error(this.owner, tag, "field count exceeds limit");
            if (kind < SaveKind.I32 || kind > SaveKind.StringIntMap) throw SaveTlv.Error(this.owner, tag, "unsupported kind");
            this.Reserve(SaveTlv.HeaderBytes, tag);
            BinaryPrimitives.WriteUInt16LittleEndian(this.bytes.AsSpan(this.position, 2), (ushort)tag);
            this.bytes[this.position + 2] = (byte)kind;
            this.position += SaveTlv.HeaderBytes;
            this.lastTag = tag;
            return this.position;
        }

        internal void EndField(int start)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(start - 4, 4), (uint)(this.position - start));
        }

        internal void WriteI32(int tag, int value, SaveKind kind = SaveKind.I32)
        {
            int start = this.BeginField(tag, kind);
            this.Reserve(4, tag);
            BinaryPrimitives.WriteInt32LittleEndian(this.bytes.AsSpan(this.position, 4), value);
            this.position += 4;
            this.EndField(start);
        }

        internal void WriteI64(int tag, long value)
        {
            int start = this.BeginField(tag, SaveKind.I64);
            this.Reserve(8, tag);
            BinaryPrimitives.WriteInt64LittleEndian(this.bytes.AsSpan(this.position, 8), value);
            this.position += 8;
            this.EndField(start);
        }

        internal void WriteBool(int tag, bool value)
        {
            int start = this.BeginField(tag, SaveKind.Bool);
            this.Reserve(1, tag);
            this.bytes[this.position++] = value ? (byte)1 : (byte)0;
            this.EndField(start);
        }

        internal void WriteUtf8(int tag, string value)
        {
            if (value == null) throw SaveTlv.Error(this.owner, tag, "null string without fallback");
            try
            {
                int size = this.utf8.GetByteCount(value);
                if (size > SaveTlv.MaxStringBytes) throw SaveTlv.Error(this.owner, tag, "string exceeds limit");
                int start = this.BeginField(tag, SaveKind.Utf8);
                this.Reserve(size, tag);
                this.position += this.utf8.GetBytes(value, 0, value.Length, this.bytes, this.position);
                this.EndField(start);
            }
            catch (EncoderFallbackException) { throw SaveTlv.Error(this.owner, tag, "invalid UTF-16"); }
        }

        internal void WriteLongList(int tag, ObservableList<long> value)
        {
            int count = value == null ? 0 : value.Count;
            SaveTlv.AddElements(this.owner, tag, (uint)count, ref this.totalElements);
            int start = this.BeginField(tag, SaveKind.LongList);
            this.Reserve(4 + count * 8, tag);
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)count);
            this.position += 4;
            for (int i = 0; i < count; i++)
            {
                BinaryPrimitives.WriteInt64LittleEndian(this.bytes.AsSpan(this.position, 8), value[i]);
                this.position += 8;
            }
            this.EndField(start);
        }

        private readonly System.Collections.Generic.Stack<int> objectState = new System.Collections.Generic.Stack<int>();

        internal void EnterObject(int depth)
        {
            SaveTlv.CheckDepth(this.owner, depth);
            this.objectState.Push(this.lastTag);
            this.objectState.Push(this.fieldCount);
            this.lastTag = 0;
            this.fieldCount = 0;
        }

        internal void LeaveObject()
        {
            this.fieldCount = this.objectState.Pop();
            this.lastTag = this.objectState.Pop();
        }

        internal int BeginObjectItem(int tag)
        {
            this.Reserve(4, tag);
            this.position += 4;
            return this.position;
        }

        internal int BeginObjectList(int tag, int count)
        {
            SaveTlv.AddElements(this.owner, tag, (uint)count, ref this.totalElements);
            int start = this.BeginField(tag, SaveKind.ObjectList);
            this.Reserve(4, tag);
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)count);
            this.position += 4;
            return start;
        }

        internal void WriteLongIntMap(int tag, ObservableDictionary<long, int> value)
        {
            int count = value == null ? 0 : value.Count;
            SaveTlv.AddElements(this.owner, tag, (uint)count, ref this.totalElements);
            int start = this.BeginField(tag, SaveKind.LongIntMap);
            this.Reserve(4 + count * 12, tag);
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)count);
            this.position += 4;
            long[] keys = new long[count];
            if (count != 0) value.Keys.CopyTo(keys, 0);
            Array.Sort(keys);
            foreach (long key in keys)
            {
                BinaryPrimitives.WriteInt64LittleEndian(this.bytes.AsSpan(this.position, 8), key);
                BinaryPrimitives.WriteInt32LittleEndian(this.bytes.AsSpan(this.position + 8, 4), value[key]);
                this.position += 12;
            }
            this.EndField(start);
        }

        private void WriteSizedUtf8(int tag, string value, string nullReason)
        {
            if (value == null) throw SaveTlv.Error(this.owner, tag, nullReason);
            try
            {
                int size = this.utf8.GetByteCount(value);
                if (size > SaveTlv.MaxStringBytes) throw SaveTlv.Error(this.owner, tag, "string exceeds limit");
                this.Reserve(4 + size, tag);
                BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)size);
                this.position += 4;
                this.position += this.utf8.GetBytes(value, 0, value.Length, this.bytes, this.position);
            }
            catch (EncoderFallbackException) { throw SaveTlv.Error(this.owner, tag, "invalid UTF-16"); }
        }

        internal void WriteIntList(int tag, IList<int> value)
        {
            int count = value == null ? 0 : value.Count;
            SaveTlv.AddElements(this.owner, tag, (uint)count, ref this.totalElements);
            int start = this.BeginField(tag, SaveKind.IntList);
            this.Reserve(4 + count * 4, tag);
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)count);
            this.position += 4;
            for (int i = 0; i < count; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(this.bytes.AsSpan(this.position, 4), value[i]);
                this.position += 4;
            }
            this.EndField(start);
        }

        internal void WriteStringList(int tag, IList<string> value)
        {
            int count = value == null ? 0 : value.Count;
            SaveTlv.AddElements(this.owner, tag, (uint)count, ref this.totalElements);
            int start = this.BeginField(tag, SaveKind.StringList);
            this.Reserve(4, tag);
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)count);
            this.position += 4;
            for (int i = 0; i < count; i++)
            {
                this.WriteSizedUtf8(tag, value[i], "null string item");
            }
            this.EndField(start);
        }

        internal void WriteStringIntMap(int tag, IDictionary<string, int> value)
        {
            int count = value == null ? 0 : value.Count;
            SaveTlv.AddElements(this.owner, tag, (uint)count, ref this.totalElements);
            int start = this.BeginField(tag, SaveKind.StringIntMap);
            this.Reserve(4, tag);
            BinaryPrimitives.WriteUInt32LittleEndian(this.bytes.AsSpan(this.position, 4), (uint)count);
            this.position += 4;
            string[] keys = new string[count];
            if (count != 0) value.Keys.CopyTo(keys, 0);
            for (int i = 0; i < count; i++)
            {
                if (keys[i] == null) throw SaveTlv.Error(this.owner, tag, "null map key");
            }
            Array.Sort(keys, StringComparer.Ordinal);
            foreach (string key in keys)
            {
                this.WriteSizedUtf8(tag, key, "null map key");
                this.Reserve(4, tag);
                BinaryPrimitives.WriteInt32LittleEndian(this.bytes.AsSpan(this.position, 4), value[key]);
                this.position += 4;
            }
            this.EndField(start);
        }

        internal byte[] ToArray()
        {
            byte[] result = new byte[this.position];
            Array.Copy(this.bytes, result, this.position);
            return result;
        }
    }
}
