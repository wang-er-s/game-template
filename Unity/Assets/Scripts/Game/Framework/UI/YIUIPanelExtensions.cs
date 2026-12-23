using System;
using DG.Tweening;
using UnityEngine.UI;
using YIUIFramework;

namespace ET
{
    [ComponentOf]
    internal sealed class YIUITweenTrackComponent : Entity, IAwake<long>, IDestroy
    {
        private long trackedInstanceId;

        void IAwake<long>.Awake(long instanceId)
        {
            this.trackedInstanceId = instanceId;
        }

        void IDestroy.Destroy()
        {
            if (this.trackedInstanceId != 0)
            {
                DOTween.Kill(this.trackedInstanceId);
                this.trackedInstanceId = 0;
            }
        }
    }

    public static class YIUIPanelExtensions
    {
        public static ETTask SetSpriteAsync(this Entity view, Image image, string assetPath, Func<string> checkAssetPath = null, Action<Image> onLoadFinish = null)
        {
            return YIUIImageHelper.SetImageSprite(image, assetPath, view, checkAssetPath, onLoadFinish);
        }

        public static ETTask SetRawImageAsync(this Entity view, RawImage image, string assetPath, Func<string> checkAssetPath = null, Action<RawImage> onLoadFinish = null)
        {
            return YIUIImageHelper.SetRawImageTex(image, assetPath, view, checkAssetPath, onLoadFinish);
        }

        [EnableAccessEntiyChild]
        public static T TrackBy<T>(this T tween, Entity owner) where T : Tween
        {
            if (tween == null)
            {
                return null;
            }

            if (owner == null || owner.IsDisposed)
            {
                tween.Kill();
                return tween;
            }

            long id = owner.InstanceId;
            if (owner.GetComponent<YIUITweenTrackComponent>() == null)
            {
                owner.AddComponent<YIUITweenTrackComponent, long>(id, true);
            }

            tween.SetId(id);
            return tween;
        }

        public static int KillTrackedTweens(this Entity owner, bool complete = false)
        {
            if (owner == null || owner.InstanceId == 0)
            {
                return 0;
            }

            return DOTween.Kill(owner.InstanceId, complete);
        }
    }
}
