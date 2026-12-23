using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YIUIFramework;

namespace ET
{
    public partial class UIRedDotPanelComponent : Entity, IYIUIInitialize, IYIUIOpen,
            IYIUIEvent<OnClickParentListEvent>, IYIUIEvent<OnClickChildListEvent>, IYIUIEvent<OnClickItemEvent>, IDestroy
    {
        public YIUILoopScroll<RedDotData, UIRedDotDataItemComponent>   m_SearchScroll;
        public List<RedDotData>                                        m_CurrentDataList      = new List<RedDotData>();
        public Dictionary<int, ERedDotKeyType>                         m_AllDropdownSearchDic = new Dictionary<int, ERedDotKeyType>();
        public List<TMP_Dropdown.OptionData>                           m_DropdownOptionData   = new List<TMP_Dropdown.OptionData>();
        public RedDotData                                              m_InfoData;
        public YIUILoopScroll<RedDotStack, UIRedDotStackItemComponent> m_StackScroll;

        void IYIUIInitialize.Init()
        {
            this.RemoveInfoChanged();
            this.InitInfo();
            this.m_SearchScroll = new YIUILoopScroll<RedDotData, UIRedDotDataItemComponent>(this, this.u_ComSearchScroll, this.SearchRenderer);
            this.InitDropdownSearchDic();
        }

        async ETTask<bool> IYIUIOpen.OnOpen()
        {
            await ETTask.CompletedTask;
            return true;
        }

        void IDestroy.Destroy()
        {
            this.RemoveInfoChanged();
        }

        #region Search

        private void SearchRenderer(int index, RedDotData data, UIRedDotDataItemComponent item, bool select)
        {
            item.RefreshData(data);
        }

        private void InitDropdownSearchDic()
        {
            this.u_ComDropdownSearch.ClearOptions();
            this.m_AllDropdownSearchDic.Clear();
            this.m_DropdownOptionData.Clear();
            var index = 0;
            foreach (ERedDotKeyType key in Enum.GetValues(typeof(ERedDotKeyType)))
            {
                if (key == ERedDotKeyType.None) continue;
                var des = RedDotMgr.Inst.GetKeyDes(key);
                if (string.IsNullOrEmpty(des)) continue;

                this.m_DropdownOptionData.Add(new TMP_Dropdown.OptionData(des));
                this.m_AllDropdownSearchDic.Add(index, key);
                index++;
            }

            this.u_ComDropdownSearch.AddOptions(this.m_DropdownOptionData);
        }

        private void RefreshSearchKey(ERedDotKeyType key)
        {
            var data = RedDotMgr.Inst.GetData(key);
            if (data == null) return;

            this.m_CurrentDataList.Clear();
            this.m_CurrentDataList.Add(data);
            this.RefreshSearchScroll();
            this.ResetStackInfo(data);
        }

        internal void OnClickParentList(RedDotData data)
        {
            if (data.ParentList.Count <= 0) return;
            this.m_CurrentDataList.Clear();

            foreach (var parentData in data.ParentList)
            {
                this.m_CurrentDataList.Add(parentData);
            }

            this.RefreshSearchScroll();
        }

        private void RefreshSearchScroll()
        {
            this.m_SearchScroll.SetDataRefresh(this.m_CurrentDataList);
        }

        internal void OnClickChildList(RedDotData data)
        {
            if (data.ChildList.Count <= 0) return;
            this.m_CurrentDataList.Clear();

            foreach (var childData in data.ChildList)
            {
                this.m_CurrentDataList.Add(childData);
            }

            this.RefreshSearchScroll();
        }

        internal void OnClickItem(RedDotData data)
        {
            this.ResetStackInfo(data);
        }

        #endregion

        #region Info

        private void InitInfo()
        {
            this.m_StackScroll = new YIUILoopScroll<RedDotStack, UIRedDotStackItemComponent>(this, this.u_ComStackScroll, this.StackRenderer);
        }

        private void StackRenderer(int index, RedDotStack data, UIRedDotStackItemComponent item, bool select)
        {
            item.RefreshData(data);
        }

        private void ResetStackInfo(RedDotData data)
        {
            if (this.m_InfoData == data)
            {
                return;
            }

            this.RemoveInfoChanged();
            this.m_InfoData = data;
            RedDotMgr.Inst.AddChanged(this.m_InfoData.Key, this.OnInfoChangeCount);
            this.u_ComInputChangeCount.text = this.m_InfoData.Count.ToString();
            this.RefreshInfoScroll();
        }

        private void RemoveInfoChanged()
        {
            if (this.m_InfoData != null)
            {
                RedDotMgr.Inst.RemoveChanged(this.m_InfoData.Key, this.OnInfoChangeCount);
            }
        }

        private void RefreshInfoScroll()
        {
            if (this.m_InfoData == null)
            {
                return;
            }

            this.m_StackScroll.SetDataRefresh(this.m_InfoData.StackList);
        }

        private void OnInfoChangeCount(int obj)
        {
            this.RefreshInfoScroll();
            this.RefreshSearchScroll();
        }

        private void ChangeInfoCount(int count)
        {
            if (this.m_InfoData == null)
            {
                return;
            }

            RedDotMgr.Inst.SetCount(this.m_InfoData.Key, count);
        }

        private void ChangeToggleRefreshStack()
        {
            this.RefreshInfoScroll();
        }

        #endregion

        #region YIUIEvent

        private void OnEventInputSearchEndAction(string p1)
        {
            if (string.IsNullOrEmpty(p1))
            {
                return;
            }

            var result = Enum.TryParse(p1, out ERedDotKeyType key);
            if (!result)
            {
                Debug.LogError($"没有找到这个枚举 {p1}");
                return;
            }

            this.RefreshSearchKey(key);
        }

        private void OnEventDropdownSearchAction(int p1)
        {
            if (!this.m_AllDropdownSearchDic.TryGetValue(p1, out var key))
            {
                Debug.LogError($"没有找到这个key {p1}");
                return;
            }

            this.RefreshSearchKey(key);
        }

        private void OnEventCloseAction()
        {
            this.UIPanel.Close();
        }

        private void OnEventChangeToggleYIUIFrameworkAction(bool p1)
        {
            RedDotStackHelper.StackHideYIUIFramework = p1;
            this.ChangeToggleRefreshStack();
        }

        private void OnEventChangeToggleYIUIBindAction(bool p1)
        {
            RedDotStackHelper.StackHideYIUIBind = p1;
            this.ChangeToggleRefreshStack();
        }

        private void OnEventChangeToggleUnityEngineAction(bool p1)
        {
            RedDotStackHelper.StackHideUnityEngine = p1;
            this.ChangeToggleRefreshStack();
        }

        private void OnEventChangeToggleShowStackIndexAction(bool p1)
        {
            RedDotStackHelper.ShowStackIndex = p1;
            this.ChangeToggleRefreshStack();
        }

        private void OnEventChangeToggleShowFilePathAction(bool p1)
        {
            RedDotStackHelper.ShowFilePath = p1;
            this.ChangeToggleRefreshStack();
        }

        private void OnEventChangeToggleShowFileNameAction(bool p1)
        {
            RedDotStackHelper.ShowFileNameStack = p1;
            this.ChangeToggleRefreshStack();
        }

        private void OnEventChangeCountAction(string p1)
        {
            if (string.IsNullOrEmpty(p1))
            {
                return;
            }

            var result = int.TryParse(p1, out var value);
            if (!result)
            {
                Debug.LogError($"转换失败 {p1}");
                return;
            }

            this.ChangeInfoCount(value);
        }

        #endregion
    }

    public sealed class UIRedDotPanelOnClickParentListEventSystem : YIUIEventSystem<UIRedDotPanelComponent, OnClickParentListEvent>
    {
        protected override ETTask YIUIEvent(UIRedDotPanelComponent self, OnClickParentListEvent message)
        {
            self.OnClickParentList(message.Data);
            return ETTask.CompletedTask;
        }
    }

    public sealed class UIRedDotPanelOnClickChildListEventSystem : YIUIEventSystem<UIRedDotPanelComponent, OnClickChildListEvent>
    {
        protected override ETTask YIUIEvent(UIRedDotPanelComponent self, OnClickChildListEvent message)
        {
            self.OnClickChildList(message.Data);
            return ETTask.CompletedTask;
        }
    }

    public sealed class UIRedDotPanelOnClickItemEventSystem : YIUIEventSystem<UIRedDotPanelComponent, OnClickItemEvent>
    {
        protected override ETTask YIUIEvent(UIRedDotPanelComponent self, OnClickItemEvent message)
        {
            self.OnClickItem(message.Data);
            return ETTask.CompletedTask;
        }
    }

    public struct OnClickParentListEvent
    {
        public RedDotData Data;
    }

    public struct OnClickChildListEvent
    {
        public RedDotData Data;
    }

    public struct OnClickItemEvent
    {
        public RedDotData Data;
    }
}
