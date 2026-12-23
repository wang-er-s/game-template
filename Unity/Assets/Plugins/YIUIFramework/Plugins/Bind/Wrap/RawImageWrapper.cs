using System;
using UnityEngine;
using UnityEngine.UI;

namespace YIUIFramework
{
    public class RawImageWrapper : BaseWrapper<RawImage>, IFieldChangeCb<string>
    {
        Action<string> IFieldChangeCb<string>.GetFieldChangeCb()
        {
            return path =>
            {
                if(string.IsNullOrEmpty(path)) return;
                YIUILoadHelper.LoadAssetAsync<Texture>(path).OnFinish((e, sprite) =>
                    {
                        if(e != null) return;
                        if (Component != null)
                        {
                            Component.texture = sprite;
                        }
                    });
            };
        }
    }
}