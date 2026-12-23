using System.Collections;
using System.Collections.Generic;

namespace ET
{
    [GameModule((int)GameModuleEnum.Backpack, (int)GameModuleSortEnum.UnLock1, codecType: typeof(BackpackModuleDocumentCodec))]
    [ComponentOf(typeof(Scene))]
    [GetSetDataClass(typeof(BackpackModuleData))]
    public partial class BackpackModule : Entity, IAwake, IModule, IDestroy
    {
        private BackpackModuleData backpackModuleData;
        private BackpackItemInfo coinItem;
        private BackpackItemInfo diamondItem;

        public void Awake()
        {
        }

        void IDestroy.Destroy()
        {
            this.UnbindData();
        }

        partial void OnUnbindData()
        {
            this.coinItem = null;
            this.diamondItem = null;
        }

        public void UpdateByItemId(long id, int count)
        {
            var item = this.GetByItemId(id);
            if (item == null)
            {
                Log.Error($"物品不存在: id={id}");
                return;
            }

            this.TrackCurrencyReference(item);

            if (item.Count + count < 0)
            {
                Log.Error($"物品数量不足: id={id}, current={item.Count}, delta={count}");
                return;
            }

            item.Count += count;
            this.MarkDirty();

            if (item.Count <= 0 && item != this.coinItem && item != this.diamondItem)
            {
                BackpackItems.Remove(id);
            }

            this.SyncCurrencyProjection(notify: true);
        }

        public void UpdateByConfigId(long id, int count)
        {
            var info = GetByConfigId(id);
            if (info == null)
            {
                if (count <= 0)
                {
                    Log.Error($"物品不存在，无法扣除: configId={id}, count={count}");
                    return;
                }
                info = new BackpackItemInfo
                        { Id = IdGenerater.Instance.GenerateId(), ItemConfigId = id, Count = 0 };
                BackpackItems.Add(info.Id, info);
            }

            UpdateByItemId(info.Id, count);
        }

        public void UpdateCoin(int count)
        {
            if (this.coinItem != null)
            {
                this.UpdateByItemId(this.coinItem.Id, count);
                return;
            }
            this.UpdateByConfigId(BackpackModuleData.CoinConfigId, count);
        }

        public void UpdateDiamond(int count)
        {
            if (this.diamondItem != null)
            {
                this.UpdateByItemId(this.diamondItem.Id, count);
                return;
            }
            this.UpdateByConfigId(BackpackModuleData.DiamondConfigId, count);
        }

        public BackpackItemInfo GetByItemId(long id)
        {
            BackpackItems.TryGetValue(id, out var item);
            return item;
        }

        private BackpackItemInfo GetByConfigId(long configId)
        {
            foreach (var itemInfo in this.BackpackItems.Values)
            {
                if (itemInfo.ItemConfigId == configId)
                {
                    return itemInfo;
                }
            }
            return null;
        }

        public IReadOnlyDictionary<long, BackpackItemInfo> AllItems => this.BackpackItems;

        public async ETTask<bool> InitData(IPlayerDataStore store)
        {
            if (store == null)
            {
                return false;
            }
            if (!store.TryGetDocumentData(ModuleId, out BackpackModuleData data) || data == null)
            {
                return false;
            }

            this.BindData(data, store);

            if (store.IsNew(ModuleId))
            {
                this.GrantInitialItems();
            }
            this.RebuildCurrencyReferences();

            await ETTask.CompletedTask;
            return true;
        }

        public async ETTask AfterInitData()
        {
            this.PostData();
            await ETTask.CompletedTask;
        }

        private void GrantInitialItems()
        {
            if (this.BackpackItems.Count > 0)
            {
                return;
            }

            this.coinItem = new BackpackItemInfo() { Id = 1, ItemConfigId = BackpackModuleData.CoinConfigId, Count = 5000 };
            this.diamondItem = new BackpackItemInfo() { Id = 2, ItemConfigId = BackpackModuleData.DiamondConfigId, Count = 1000 };
            this.BackpackItems.Add(1, this.coinItem);
            this.BackpackItems.Add(2, this.diamondItem);
        }

        private void TrackCurrencyReference(BackpackItemInfo item)
        {
            if (item == null)
            {
                return;
            }
            if (item.ItemConfigId == BackpackModuleData.CoinConfigId)
            {
                this.coinItem = item;
            }
            else if (item.ItemConfigId == BackpackModuleData.DiamondConfigId)
            {
                this.diamondItem = item;
            }
        }

        private void RebuildCurrencyReferences()
        {
            this.coinItem = null;
            this.diamondItem = null;
            foreach (BackpackItemInfo item in this.BackpackItems.Values)
            {
                this.TrackCurrencyReference(item);
            }

            this.SyncCurrencyProjection(notify: false);
        }

        private void SyncCurrencyProjection(bool notify)
        {
            BackpackModuleData data = this.backpackModuleData;
            if (data == null)
            {
                return;
            }

            int coinCount = this.coinItem != null ? this.coinItem.Count : 0;
            int diamondCount = this.diamondItem != null ? this.diamondItem.Count : 0;
            if (notify)
            {
                if (this.CoinCount != coinCount)
                {
                    this.CoinCount = coinCount;
                }

                if (this.DiamondCount != diamondCount)
                {
                    this.DiamondCount = diamondCount;
                }

                if (this.CoinCount < 0 || this.DiamondCount < 0)
                {
                    Log.Error($"金币或钻石数量异常: CoinCount={this.CoinCount}, DiamondCount={this.DiamondCount}");
                }
                return;
            }

            if (data.CoinCount != coinCount)
            {
                data.CoinCount = coinCount;
            }
            if (data.DiamondCount != diamondCount)
            {
                data.DiamondCount = diamondCount;
            }
        }
    }
}
