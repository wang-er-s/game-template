using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 背包物品类型；未知枚举值拒绝加载，不使用多态类型协议。
    /// </summary>
    public enum BackpackItemKind
    {
        Normal = 0,
    }

    /// <summary>
    /// 背包模块文档编解码器：直接基于有界 TLV 读写 BackpackModuleData。
    /// 根字段：1 Items(ObjectList)；物品条目：1 Id(I64)、2 ItemConfigId(I64)、3 Count(I32)、4 Kind(Enum32)。
    /// 按有符号 Id 升序写入；金币/钻石不独立落盘，读档后由背包物品权威投影重建，且拒绝重复货币条目与未知 Kind。
    /// </summary>
    public sealed class BackpackModuleDocumentCodec : IPlayerDocumentCodec<BackpackModuleData>
    {
        private const string Owner = "ET.BackpackModuleData";
        public int ModuleId => (int)GameModuleEnum.Backpack;

        public int SchemaVersion => 1;

        public BackpackModuleData CreateDefault()
        {
            return new BackpackModuleData();
        }

        public byte[] Encode(BackpackModuleData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            SaveTlvWriter writer = new SaveTlvWriter(Owner);
            SaveTlv.CheckDepth(Owner, 1);
            writer.EnterObject(1);
            WriteItems(writer, data.BackpackItems);
            writer.LeaveObject();
            return writer.ToArray();
        }

        public BackpackModuleData Decode(byte[] payload)
        {
            SaveTlvReader reader = new SaveTlvReader(payload, Owner);
            SaveTlv.CheckDepth(Owner, 1);
            BackpackModuleData data = new BackpackModuleData();
            int lastTag = 0;
            int fieldCount = 0;
            int end = reader.Length;
            while (reader.Position < end)
            {
                int tag = reader.ReadHeader(end, 1, ref lastTag, ref fieldCount, out SaveKind kind, out int valueEnd);
                switch (tag)
                {
                    case 1:
                        reader.ExpectKind(kind, SaveKind.ObjectList, tag);
                        ReadItems(reader, valueEnd, tag, data);
                        break;
                    default:
                        reader.Skip(kind, valueEnd, tag, 1);
                        break;
                }
                if (reader.Position != valueEnd)
                {
                    throw SaveTlv.Error(Owner, tag, "unconsumed value");
                }
            }
            return data;
        }

        private static void WriteItems(SaveTlvWriter writer, ObservableDictionary<long, BackpackItemInfo> items)
        {
            int count = items == null ? 0 : items.Count;
            if (count == 0)
            {
                int emptyStart = writer.BeginObjectList(1, 0);
                writer.EndField(emptyStart);
                return;
            }

            if (count > SaveTlv.MaxCollectionCount)
            {
                throw SaveTlv.Error(Owner, 1, "collection budget exceeded");
            }

            long[] keys = new long[count];
            int index = 0;
            bool seenCoin = false;
            bool seenDiamond = false;
            foreach (KeyValuePair<long, BackpackItemInfo> pair in items)
            {
                BackpackItemInfo item = pair.Value;
                if (item == null)
                {
                    throw new PlayerDocumentDataException("Backpack item with id " + pair.Key + " is null.");
                }
                if (item.Id != pair.Key)
                {
                    throw new PlayerDocumentDataException("Backpack item Id " + item.Id + " does not match dictionary key " + pair.Key + ".");
                }
                ResolveKind(item);
                if (item.ItemConfigId == BackpackModuleData.CoinConfigId)
                {
                    if (seenCoin)
                    {
                        throw new PlayerDocumentDataException("Duplicate coin item in backpack.");
                    }
                    seenCoin = true;
                }
                else if (item.ItemConfigId == BackpackModuleData.DiamondConfigId)
                {
                    if (seenDiamond)
                    {
                        throw new PlayerDocumentDataException("Duplicate diamond item in backpack.");
                    }
                    seenDiamond = true;
                }
                keys[index++] = pair.Key;
            }
            Array.Sort(keys);

            int listStart = writer.BeginObjectList(1, count);
            for (int i = 0; i < count; i++)
            {
                BackpackItemInfo item = items[keys[i]];
                BackpackItemKind kind = ResolveKind(item);
                int itemStart = writer.BeginObjectItem(1);
                SaveTlv.CheckDepth(Owner, 2);
                writer.EnterObject(2);
                writer.WriteI64(1, item.Id);
                writer.WriteI64(2, item.ItemConfigId);
                writer.WriteI32(3, item.Count);
                writer.WriteI32(4, (int)kind, SaveKind.Enum32);
                writer.LeaveObject();
                writer.EndField(itemStart);
            }
            writer.EndField(listStart);
        }

        private static BackpackItemKind ResolveKind(BackpackItemInfo item)
        {
            Type runtimeType = item.GetType();
            if (runtimeType == typeof(BackpackItemInfo))
            {
                return BackpackItemKind.Normal;
            }
            throw new PlayerDocumentDataException("Unknown backpack item type: " + runtimeType.Name + ".");
        }

        private static void ReadItems(SaveTlvReader reader, int end, int parentTag, BackpackModuleData data)
        {
            int count = reader.ReadObjectListCount(end, parentTag);
            ObservableDictionary<long, BackpackItemInfo> items = new ObservableDictionary<long, BackpackItemInfo>();
            long lastId = 0L;
            bool seenCoin = false;
            bool seenDiamond = false;
            int coinCount = 0;
            int diamondCount = 0;
            for (int i = 0; i < count; i++)
            {
                int itemEnd = reader.ReadObjectEnd(end, parentTag);
                SaveTlv.CheckDepth(Owner, 2);
                int lastTag = 0;
                int fieldCount = 0;
                bool hasId = false;
                bool hasConfigId = false;
                bool hasCount = false;
                bool hasKind = false;
                long id = 0L;
                long configId = 0L;
                int itemCount = 0;
                int kindValue = 0;
                while (reader.Position < itemEnd)
                {
                    int tag = reader.ReadHeader(itemEnd, 2, ref lastTag, ref fieldCount, out SaveKind kind, out int valueEnd);
                    switch (tag)
                    {
                        case 1:
                            reader.ExpectKind(kind, SaveKind.I64, tag);
                            id = reader.ReadI64(valueEnd, tag);
                            hasId = true;
                            break;
                        case 2:
                            reader.ExpectKind(kind, SaveKind.I64, tag);
                            configId = reader.ReadI64(valueEnd, tag);
                            hasConfigId = true;
                            break;
                        case 3:
                            reader.ExpectKind(kind, SaveKind.I32, tag);
                            itemCount = reader.ReadI32(valueEnd, tag);
                            hasCount = true;
                            break;
                        case 4:
                            reader.ExpectKind(kind, SaveKind.Enum32, tag);
                            kindValue = reader.ReadI32(valueEnd, tag);
                            hasKind = true;
                            break;
                        default:
                            reader.Skip(kind, valueEnd, tag, 2);
                            break;
                    }
                    if (reader.Position != valueEnd)
                    {
                        throw SaveTlv.Error(Owner, tag, "unconsumed value");
                    }
                }
                if (!hasId || !hasConfigId || !hasCount || !hasKind)
                {
                    throw SaveTlv.Error(Owner, parentTag, "backpack item entry missing required field");
                }
                if (i > 0 && id <= lastId)
                {
                    throw SaveTlv.Error(Owner, parentTag, "backpack item IDs must strictly increase");
                }
                lastId = id;

                BackpackItemInfo item;
                switch ((BackpackItemKind)kindValue)
                {
                    case BackpackItemKind.Normal:
                        item = new BackpackItemInfo();
                        break;
                    default:
                        throw new PlayerDocumentDataException("Unknown backpack item kind: " + kindValue);
                }

                item.Id = id;
                item.ItemConfigId = configId;
                item.Count = itemCount;
                items[id] = item;

                if (configId == BackpackModuleData.CoinConfigId)
                {
                    if (seenCoin)
                    {
                        throw new PlayerDocumentDataException("Duplicate coin item in backpack.");
                    }
                    seenCoin = true;
                    coinCount = itemCount;
                }
                else if (configId == BackpackModuleData.DiamondConfigId)
                {
                    if (seenDiamond)
                    {
                        throw new PlayerDocumentDataException("Duplicate diamond item in backpack.");
                    }
                    seenDiamond = true;
                    diamondCount = itemCount;
                }
            }
            data.BackpackItems = items;
            data.CoinCount = coinCount;
            data.DiamondCount = diamondCount;
        }
    }
}
