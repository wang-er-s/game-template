using System;
using UnityEngine;
using UnityEngine.UI;

namespace YIUIFramework
{
    public class ImageWrapper : BaseWrapper<Image>, IFieldChangeCb<string>, IFieldChangeCb<float>
    {
        Action<string> IFieldChangeCb<string>.GetFieldChangeCb()
        {
            return path =>
            {
                if (string.IsNullOrEmpty(path)) return;
                YIUILoadHelper.LoadAssetAsync<Sprite>(path).OnFinish((e, sprite) =>
                {
                    if(e != null) return;
                    if (Component != null)
                    {
                        Component.sprite = sprite;
                    }
                });
            };
        }

        public Action<float> GetFieldChangeCb()
        {
            return progress =>
            {
                this.Component.fillAmount = progress;
            };
        }
    }
}