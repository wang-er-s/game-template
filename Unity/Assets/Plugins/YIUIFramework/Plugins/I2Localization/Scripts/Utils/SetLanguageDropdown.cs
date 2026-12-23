using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace I2.Loc
{
    [AddComponentMenu("I2/Localization/SetLanguage Dropdown")]
    public class SetLanguageDropdown : MonoBehaviour
    {
#if UNITY_5_2 || UNITY_5_3 || UNITY_5_4_OR_NEWER
        private void OnEnable()
        {
            Dropdown dropdown = GetComponent<Dropdown>();
            if (dropdown == null)
            {
                return;
            }

            string currentLanguage = LocalizationManager.CurrentLanguage;
            if (LocalizationManager.Sources.Count == 0)
            {
                LocalizationManager.UpdateSources();
            }

            List<string> languages = LocalizationManager.GetAllLanguages();

            // Fill the dropdown elements
            dropdown.ClearOptions();
            dropdown.AddOptions(languages);

            dropdown.value = languages.IndexOf(currentLanguage);
            dropdown.onValueChanged.RemoveListener(OnValueChanged);
            dropdown.onValueChanged.AddListener(OnValueChanged);
        }

        private void OnValueChanged(int index)
        {
            Dropdown dropdown = GetComponent<Dropdown>();
            if (index < 0)
            {
                index = 0;
                dropdown.value = index;
            }

            LocalizationManager.CurrentLanguage = dropdown.options[index].text;
        }
#endif
    }
}