using System;
using UnityEngine;
using System.Collections.Generic;
using DG.Tweening;

namespace ET
{
    public partial class UILoadingPanelComponent : Entity, IYIUIInitialize, IYIUIOpen<UILoadingInitData>, IDestroy, IUpdate
    {
        private ObservableProperty<float> loadProgress;
        private ObservableProperty<string> tips;
        private ObservableProperty<string> bgPath;
        private ObservableProperty<string> progressTips;
        private Queue<UILoadingInitData> loadingDataQueue = new();
        private UILoadingInitData currentLoadingData;
        private float targetProgress;
        private bool currentLoadFinish = false;

        void IYIUIInitialize.Init()
        {
        }

        public async ETTask<bool> OnOpen(UILoadingInitData data)
        {
            loadProgress = this.UIBind.AllocProperty<float>(0);
            tips = this.UIBind.AllocProperty("");
            bgPath = this.UIBind.AllocProperty("");
            progressTips = this.UIBind.AllocProperty("");
            _ = this.img_RotateIcon.transform.DORotate(new Vector3(0, 0, 360), 1, RotateMode.FastBeyond360).SetEase(Ease.Linear)
                    .SetLoops(-1, LoopType.Restart);
            AddData(data);
            this.Bind();
            await ETTask.CompletedTask;
            return true;
        }

        private void Bind()
        {
            this.UIBind.AddUnRegister(this.loadProgress.AddListener(progress =>
            {
                this.img_Progress.fillAmount = progress;
                this.UpdateProgressText();
            }));
            this.UIBind.AddUnRegister(this.progressTips.AddListenerWithoutCall(_ => this.UpdateProgressText()));
            this.UIBind.Bind(this.txt_Tips, this.tips);
            if (!string.IsNullOrEmpty(this.bgPath))
            {
                this.UIBind.Bind(this.img_Bg, this.bgPath);
            }
        }

        private void UpdateProgressText()
        {
            string progressPercent = $"{(this.loadProgress.Value * 100):f0}%";
            this.txt_Progress.text = string.IsNullOrEmpty(this.progressTips.Value)
                    ? progressPercent
                    : $"{this.progressTips.Value} {progressPercent}";
        }

        private void AddData(UILoadingInitData data)
        {
            loadingDataQueue.Enqueue(data);
            if (currentLoadingData == null || currentLoadingData.LoadEvent.IsDone)
            {
                RunNextLoadingData();
            }
        }

        private void SetLoadProgress(UILoadingInitData data)
        {
            currentLoadFinish = false;
            this.progressTips.Value = data.ProgressTips;
            this.tips.Value = data.Tips;
            this.bgPath.Value = data.BgPath;
            data.LoadEvent.Callbackable().OnProgressCallback(f => { targetProgress = Mathf.Clamp(f, 0, 1); });
            data.LoadEvent.Callbackable().OnCallback(result =>
            {
                currentLoadFinish = true;
                targetProgress = 1;
            });
        }

        private void RunNextLoadingData()
        {
            if (currentLoadingData != null)
            {
                currentLoadingData.Dispose();
                currentLoadingData = null;
            }

            if (loadingDataQueue.Count > 0)
            {
                currentLoadingData = loadingDataQueue.Dequeue();
                SetLoadProgress(currentLoadingData);
            }
        }

        void IUpdate.Update()
        {
            if (currentLoadingData == null)
            {
                return;
            }

            if (!currentLoadingData.FadeProgress && currentLoadingData.LoadEvent.IsDone)
            {
                if (currentLoadingData.AutoClose)
                {
                    currentLoadingData.Dispose();
                    currentLoadingData = null;
                    this.UIPanel.Close();
                    return;
                }

                RunNextLoadingData();
                return;
            }

            if (loadProgress.Value < targetProgress)
            {
                if (currentLoadingData.FadeProgress)
                {
                    loadProgress.Value = Mathf.Clamp(loadProgress.Value + Time.deltaTime, 0, targetProgress);
                }
                else
                {
                    loadProgress.Value = targetProgress;
                }
            }
            else if (loadProgress.Value > targetProgress + 0.01f)
            {
                loadProgress.Value = targetProgress;
            }
            else if (this.currentLoadFinish && this.loadProgress > 0.99f)
            {
                if (currentLoadingData.AutoClose)
                {
                    currentLoadingData.Dispose();
                    currentLoadingData = null;
                    this.UIPanel.Close();
                    return;
                }

                RunNextLoadingData();
            }
        }

        void IDestroy.Destroy()
        {
            this.img_RotateIcon.transform.DOKill();
            if (this.currentLoadingData != null)
            {
                this.currentLoadingData.Dispose();
                this.currentLoadingData = null;
            }

            while (this.loadingDataQueue.Count > 0)
            {
                this.loadingDataQueue.Dequeue()?.Dispose();
            }
        }
    }

    public class UILoadingInitData : IDisposable
    {
        public IProgressResult<float> LoadEvent;
        public string Tips;
        public string BgPath;
        public string ProgressTips;
        public bool FadeProgress;
        public bool AutoClose;

        public static UILoadingInitData Create(IProgressResult<float> inLoadEvent, string inProgressTips = "", string inTips = "",
        string inBgPath = "", bool fadeProgress = true, bool autoClose = true)
        {
            var result = ObjectPool.Instance.Fetch<UILoadingInitData>();
            result.Tips = inTips;
            result.ProgressTips = inProgressTips;
            result.BgPath = inBgPath;
            result.LoadEvent = inLoadEvent;
            result.FadeProgress = fadeProgress;
            result.AutoClose = autoClose;
            return result;
        }

        public void Dispose()
        {
            this.LoadEvent = null;
            this.Tips = null;
            this.BgPath = null;
            this.ProgressTips = null;
            ObjectPool.Instance.Recycle(this);
        }
    }
}