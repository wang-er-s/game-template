using System;
using ET;
using UnityEngine;
using UnityEngine.UI;

namespace YIUIFramework
{
    public static class YIUIImageHelper
    {
        /// <summary>
        /// 给图片加载Sprite
        /// </summary>
        /// <param name="checkAssetPath">循环列表中用作判断加载后是否切换了数据</param>
        public static async ETTask SetImageSprite(Image image, string assetPath, Entity view, Func<string> checkAssetPath = null, Action<Image> onLoadFinish = null)
        {
            if (image == null || view == null || view.IsDisposed)
            {
                return;
            }

            var cache = view.GetComponent<YIUIResCacheComponent>() ?? view.AddComponent<YIUIResCacheComponent>(true);
            EntityRef<Entity> viewRef = view;
            int targetId = image.GetInstanceID();
            int version = cache.NextRequestVersion(targetId);
            if (assetPath.IsNullOrEmpty())
            {
                return;
            }

            var sprite = await YIUILoadHelper.LoadAssetAsync<Sprite>(assetPath);
            if (sprite == null)
            {
                return;
            }

            Entity currentView = viewRef;
            if (currentView == null || currentView.IsDisposed || image == null)
            {
                YIUILoadHelper.Release(sprite);
                return;
            }

            var currentCache = currentView.GetComponent<YIUIResCacheComponent>();
            if (currentCache == null
                || !currentCache.IsLatestRequest(targetId, version)
                || (checkAssetPath != null && checkAssetPath() != assetPath))
            {
                YIUILoadHelper.Release(sprite);
                return;
            }

            currentCache.AddRes(sprite);
            image.sprite = sprite;
            onLoadFinish?.Invoke(image);
        }
        
        /// <summary>
        /// 给图片加载Texture
        /// </summary>
        /// <param name="checkAssetPath">循环列表中用作判断加载后是否切换了数据</param>
        public static async ETTask SetRawImageTex(RawImage image, string assetPath, Entity view, Func<string> checkAssetPath = null, Action<RawImage> onLoadFinish = null)
        {
            if (image == null || view == null || view.IsDisposed)
            {
                return;
            }

            var cache = view.GetComponent<YIUIResCacheComponent>() ?? view.AddComponent<YIUIResCacheComponent>(true);
            EntityRef<Entity> viewRef = view;
            int targetId = image.GetInstanceID();
            int version = cache.NextRequestVersion(targetId);
            if (assetPath.IsNullOrEmpty())
            {
                return;
            }

            var texture = await YIUILoadHelper.LoadAssetAsync<Texture>(assetPath);
            if (texture == null)
            {
                return;
            }

            Entity currentView = viewRef;
            if (currentView == null || currentView.IsDisposed || image == null)
            {
                YIUILoadHelper.Release(texture);
                return;
            }

            var currentCache = currentView.GetComponent<YIUIResCacheComponent>();
            if (currentCache == null
                || !currentCache.IsLatestRequest(targetId, version)
                || (checkAssetPath != null && checkAssetPath() != assetPath))
            {
                YIUILoadHelper.Release(texture);
                return;
            }

            currentCache.AddRes(texture);
            image.texture = texture;
            onLoadFinish?.Invoke(image);
        }
    }
}