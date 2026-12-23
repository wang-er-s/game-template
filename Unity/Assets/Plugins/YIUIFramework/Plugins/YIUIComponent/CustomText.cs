using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace YIUIFramework
{
    public class CustomText : Text
    {
        [SerializeField]
        private string languageKey;

        public static event Func<string, string> GetLanguageStr;

        protected override void Awake()
        {
            base.Awake();
            if (!string.IsNullOrEmpty(languageKey))
            {
                if (Application.isPlaying)
                {
                    if (GetLanguageStr != null) text = GetLanguageStr(languageKey);
                }
                else
                {
                    text = languageKey;
                }
            }
        }
    }
}