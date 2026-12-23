using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace I2.Loc
{
#if !UNITY_5_0 && !UNITY_5_1
    [AddComponentMenu("I2/Localization/Localize Dropdown")]
    public class LocalizeDropdown : MonoBehaviour
    {
        public List<string> _Terms = new List<string>();

        public void Start()
        {
            LocalizationManager.OnLocalizeEvent += OnLocalize;
            OnLocalize();
        }

        public void OnDestroy()
        {
            LocalizationManager.OnLocalizeEvent -= OnLocalize;
        }

        private void OnEnable()
        {
            if (_Terms.Count == 0)
            {
                FillValues();
            }

            OnLocalize();
        }

        public void OnLocalize()
        {
            if (!enabled || gameObject == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (string.IsNullOrEmpty(LocalizationManager.CurrentLanguage))
            {
                return;
            }

            UpdateLocalization();
        }

        private void FillValues()
        {
            Dropdown _Dropdown = GetComponent<Dropdown>();
            if (_Dropdown == null && I2Utils.IsPlaying())
            {
#if TextMeshPro
                FillValuesTMPro();
#endif
                return;
            }

            foreach (Dropdown.OptionData term in _Dropdown.options)
            {
                _Terms.Add(term.text);
            }
        }

        public void UpdateLocalization()
        {
            Dropdown _Dropdown = GetComponent<Dropdown>();
            if (_Dropdown == null)
            {
#if TextMeshPro
                UpdateLocalizationTMPro();
#endif
                return;
            }

            _Dropdown.options.Clear();
            foreach (string term in _Terms)
            {
                string translation = LocalizationManager.GetTranslation(term);
                _Dropdown.options.Add(new Dropdown.OptionData(translation));
            }

            _Dropdown.RefreshShownValue();
        }

#if TextMeshPro
        public void UpdateLocalizationTMPro()
        {
            TMP_Dropdown _Dropdown = GetComponent<TMP_Dropdown>();
            if (_Dropdown == null)
            {
                return;
            }

            _Dropdown.options.Clear();
            foreach (string term in _Terms)
            {
                string translation = LocalizationManager.GetTranslation(term);
                _Dropdown.options.Add(new TMP_Dropdown.OptionData(translation));
            }

            _Dropdown.RefreshShownValue();
        }

        private void FillValuesTMPro()
        {
            TMP_Dropdown _Dropdown = GetComponent<TMP_Dropdown>();
            if (_Dropdown == null)
            {
                return;
            }

            foreach (TMP_Dropdown.OptionData term in _Dropdown.options)
            {
                _Terms.Add(term.text);
            }
        }
#endif
    }
#endif
}