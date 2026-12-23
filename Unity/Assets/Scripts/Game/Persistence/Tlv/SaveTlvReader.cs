using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace ET
{
    /// <summary>
    /// 有界紧凑二进制（TLV）解码器，按编号顺序读字段、安全跳过未知或已删除编号并拦截截断或超限数据。
    /// </summary>
    internal sealed class SaveTlvReader
    {
        private readonly byte[] bytes;
        private readonly string owner;
        private readonly UTF8Encoding utf8 = new UTF8Encoding(false, true);
        private int position;
        private int totalElements;
        internal int Position => this.position;
        internal int Length => this.bytes.Length;

        internal SaveTlvReader(byte[] payload, string owner)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            if (payload.Length > SaveTlv.MaxPayloadBytes) throw SaveTlv.Error(owner, 0, "payload exceeds limit");
            this.bytes = payload;
            this.owner = owner;
        }

        private void Require(int end, int needed, int tag)
        {
            if (end < this.position || end > this.bytes.Length || needed < 0 || needed > end - this.position)
                throw SaveTlv.Error(this.owner, tag, "value crosses boundary");
        }

        internal int ReadHeader(int end, int depth, ref int lastTag, ref int fieldCount, out SaveKind kind, out int valueEnd)
        {
            SaveTlv.CheckDepth(this.owner, depth);
            this.Require(end, SaveTlv.HeaderBytes, 0);
            int tag = BinaryPrimitives.ReadUInt16LittleEndian(this.bytes.AsSpan(this.position, 2));
            kind = (SaveKind)this.bytes[this.position + 2];
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position + 3, 4));
            if (++fieldCount > SaveTlv.MaxFieldsPerObject) throw SaveTlv.Error(this.owner, tag, "field count exceeds limit");
            if (tag <= lastTag) throw SaveTlv.Error(this.owner, tag, "tags must increase from 1");
            if (kind < SaveKind.I32 || kind > SaveKind.StringIntMap) throw SaveTlv.Error(this.owner, tag, "unsupported kind");
            this.position += SaveTlv.HeaderBytes;
            if (length > (uint)(end - this.position)) throw SaveTlv.Error(this.owner, tag, "field length exceeds boundary");
            valueEnd = this.position + (int)length;
            lastTag = tag;
            return tag;
        }

        internal void ExpectKind(SaveKind actual, SaveKind expected, int tag)
        {
            if (actual != expected) throw SaveTlv.Error(this.owner, tag, "kind mismatch");
        }

        private void Exact(int end, int width, int tag)
        {
            this.Require(end, width, tag);
            if (end - this.position != width) throw SaveTlv.Error(this.owner, tag, "incorrect value width");
        }

        internal int ReadI32(int end, int tag)
        {
            this.Exact(end, 4, tag);
            int value = BinaryPrimitives.ReadInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position = end;
            return value;
        }

        internal long ReadI64(int end, int tag)
        {
            this.Exact(end, 8, tag);
            long value = BinaryPrimitives.ReadInt64LittleEndian(this.bytes.AsSpan(this.position, 8));
            this.position = end;
            return value;
        }

        internal bool ReadBool(int end, int tag)
        {
            this.Exact(end, 1, tag);
            byte value = this.bytes[this.position];
            if (value > 1) throw SaveTlv.Error(this.owner, tag, "invalid boolean");
            this.position = end;
            return value == 1;
        }

        private int StringLength(int end, int tag)
        {
            this.Require(end, 0, tag);
            int size = end - this.position;
            if (size > SaveTlv.MaxStringBytes) throw SaveTlv.Error(this.owner, tag, "string exceeds limit");
            return size;
        }

        internal string ReadUtf8(int end, int tag)
        {
            int size = this.StringLength(end, tag);
            try
            {
                string value = this.utf8.GetString(this.bytes, this.position, size);
                this.position = end;
                return value;
            }
            catch (DecoderFallbackException) { throw SaveTlv.Error(this.owner, tag, "invalid UTF-8"); }
        }

        private int LongListCount(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            int remaining = end - this.position;
            if (count != (uint)(remaining / 8) || remaining % 8 != 0)
                throw SaveTlv.Error(this.owner, tag, "list count and length differ");
            SaveTlv.AddElements(this.owner, tag, count, ref this.totalElements);
            return (int)count;
        }

        internal ObservableList<long> ReadLongList(int end, int tag)
        {
            int count = this.LongListCount(end, tag);
            ObservableList<long> value = new ObservableList<long>();
            for (int i = 0; i < count; i++)
            {
                value.Add(BinaryPrimitives.ReadInt64LittleEndian(this.bytes.AsSpan(this.position, 8)));
                this.position += 8;
            }
            return value;
        }

        internal int ReadObjectListCount(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            if (count > (uint)((end - this.position) / 4)) throw SaveTlv.Error(this.owner, tag, "object list count exceeds boundary");
            SaveTlv.AddElements(this.owner, tag, count, ref this.totalElements);
            return (int)count;
        }

        internal int ReadObjectEnd(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            if (size > (uint)(end - this.position)) throw SaveTlv.Error(this.owner, tag, "object size exceeds boundary");
            return this.position + (int)size;
        }

        private int MapCount(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            int remaining = end - this.position;
            if (remaining % 12 != 0 || count != (uint)(remaining / 12)) throw SaveTlv.Error(this.owner, tag, "map count and length differ");
            SaveTlv.AddElements(this.owner, tag, count, ref this.totalElements);
            return (int)count;
        }

        internal ObservableDictionary<long, int> ReadLongIntMap(int end, int tag)
        {
            int count = this.MapCount(end, tag);
            var result = new ObservableDictionary<long, int>();
            long previous = 0;
            for (int i = 0; i < count; i++)
            {
                long key = BinaryPrimitives.ReadInt64LittleEndian(this.bytes.AsSpan(this.position, 8));
                int value = BinaryPrimitives.ReadInt32LittleEndian(this.bytes.AsSpan(this.position + 8, 4));
                if (i != 0 && key <= previous) throw SaveTlv.Error(this.owner, tag, "map keys must increase");
                previous = key;
                this.position += 12;
                result.Add(key, value);
            }
            return result;
        }

        private int IntListCount(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            int remaining = end - this.position;
            if (remaining % 4 != 0 || count != (uint)(remaining / 4))
                throw SaveTlv.Error(this.owner, tag, "list count and length differ");
            SaveTlv.AddElements(this.owner, tag, count, ref this.totalElements);
            return (int)count;
        }

        internal List<int> ReadIntList(int end, int tag)
        {
            int count = this.IntListCount(end, tag);
            var value = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                value.Add(BinaryPrimitives.ReadInt32LittleEndian(this.bytes.AsSpan(this.position, 4)));
                this.position += 4;
            }
            return value;
        }

        private int ReadSizedUtf8Length(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            if (size > SaveTlv.MaxStringBytes) throw SaveTlv.Error(this.owner, tag, "string exceeds limit");
            if (size > (uint)(end - this.position)) throw SaveTlv.Error(this.owner, tag, "value crosses boundary");
            return (int)size;
        }

        private string ReadSizedUtf8(int end, int tag)
        {
            int size = this.ReadSizedUtf8Length(end, tag);
            try
            {
                string value = this.utf8.GetString(this.bytes, this.position, size);
                this.position += size;
                return value;
            }
            catch (DecoderFallbackException) { throw SaveTlv.Error(this.owner, tag, "invalid UTF-8"); }
        }

        private void SkipSizedUtf8(int end, int tag)
        {
            int size = this.ReadSizedUtf8Length(end, tag);
            try { this.utf8.GetCharCount(this.bytes, this.position, size); }
            catch (DecoderFallbackException) { throw SaveTlv.Error(this.owner, tag, "invalid UTF-8"); }
            this.position += size;
        }

        private int StringListCount(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            if (count > (uint)((end - this.position) / 4))
                throw SaveTlv.Error(this.owner, tag, "list count exceeds boundary");
            SaveTlv.AddElements(this.owner, tag, count, ref this.totalElements);
            return (int)count;
        }

        internal List<string> ReadStringList(int end, int tag)
        {
            int count = this.StringListCount(end, tag);
            var value = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                value.Add(this.ReadSizedUtf8(end, tag));
            }
            if (this.position != end) throw SaveTlv.Error(this.owner, tag, "unconsumed string list");
            return value;
        }

        private int StringIntMapCount(int end, int tag)
        {
            this.Require(end, 4, tag);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
            this.position += 4;
            if (count > (uint)((end - this.position) / 8))
                throw SaveTlv.Error(this.owner, tag, "map count exceeds boundary");
            SaveTlv.AddElements(this.owner, tag, count, ref this.totalElements);
            return (int)count;
        }

        internal Dictionary<string, int> ReadStringIntMap(int end, int tag)
        {
            int count = this.StringIntMapCount(end, tag);
            var result = new Dictionary<string, int>(count);
            string previous = null;
            for (int i = 0; i < count; i++)
            {
                string key = this.ReadSizedUtf8(end, tag);
                if (i != 0 && StringComparer.Ordinal.Compare(key, previous) <= 0)
                    throw SaveTlv.Error(this.owner, tag, "map keys must increase");
                previous = key;
                this.Require(end, 4, tag);
                int value = BinaryPrimitives.ReadInt32LittleEndian(this.bytes.AsSpan(this.position, 4));
                this.position += 4;
                result.Add(key, value);
            }
            if (this.position != end) throw SaveTlv.Error(this.owner, tag, "unconsumed map");
            return result;
        }

        private void ScanObject(int end, int depth)
        {
            SaveTlv.CheckDepth(this.owner, depth);
            int last = 0, fields = 0;
            while (this.position < end)
            {
                SaveKind kind; int valueEnd;
                int tag = this.ReadHeader(end, depth, ref last, ref fields, out kind, out valueEnd);
                this.Skip(kind, valueEnd, tag, depth);
            }
        }

        internal void Skip(SaveKind kind, int end, int tag, int depth = 1)
        {
            switch (kind)
            {
                case SaveKind.I32:
                case SaveKind.Enum32: this.ReadI32(end, tag); break;
                case SaveKind.I64: this.ReadI64(end, tag); break;
                case SaveKind.Bool: this.ReadBool(end, tag); break;
                case SaveKind.Utf8:
                    int size = this.StringLength(end, tag);
                    try { this.utf8.GetCharCount(this.bytes, this.position, size); }
                    catch (DecoderFallbackException) { throw SaveTlv.Error(this.owner, tag, "invalid UTF-8"); }
                    this.position = end;
                    break;
                case SaveKind.LongList:
                    this.LongListCount(end, tag);
                    this.position = end;
                    break;
                case SaveKind.LongIntMap:
                    this.MapCount(end, tag);
                    this.position = end;
                    break;
                case SaveKind.Object: this.ScanObject(end, depth + 1); break;
                case SaveKind.ObjectList:
                    int count = this.ReadObjectListCount(end, tag);
                    for (int i = 0; i < count; i++) this.ScanObject(this.ReadObjectEnd(end, tag), depth + 1);
                    if (this.position != end) throw SaveTlv.Error(this.owner, tag, "unconsumed object list");
                    break;
                case SaveKind.IntList:
                    this.IntListCount(end, tag);
                    this.position = end;
                    break;
                case SaveKind.StringList:
                    int strCount = this.StringListCount(end, tag);
                    for (int i = 0; i < strCount; i++) this.SkipSizedUtf8(end, tag);
                    if (this.position != end) throw SaveTlv.Error(this.owner, tag, "unconsumed string list");
                    break;
                case SaveKind.StringIntMap:
                    int mapCount = this.StringIntMapCount(end, tag);
                    for (int i = 0; i < mapCount; i++)
                    {
                        this.SkipSizedUtf8(end, tag);
                        this.Require(end, 4, tag);
                        this.position += 4;
                    }
                    if (this.position != end) throw SaveTlv.Error(this.owner, tag, "unconsumed map");
                    break;
                default: throw SaveTlv.Error(this.owner, tag, "unsupported kind");
            }
        }
    }
}
