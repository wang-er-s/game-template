#if UNITY_EDITOR
using ET;
using Sirenix.OdinInspector;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YIUIFramework
{
    public partial class UIMark
    {
        public string FieldName;

        [ValueDropdown("Components")]
        public Object CurComponent;

        private List<Object> Components;

        public bool IgnoreSelf;

        public bool IgnoreChild;

        private void Awake()
        {
            RefreshComponent();
            if (!string.IsNullOrEmpty(FieldName)) return;
            FieldName = gameObject.name.LowercaseFirst();
            foreach (var component in Components)
            {
                if (component == DefaultComponent(this.gameObject))
                {
                    CurComponent = component;
                    break;
                }
            }
        }

        private void Update()
        {
            if (Application.isPlaying) return;
            RefreshComponent();
        }

        private void RefreshComponent()
        {
            Components = gameObject.GetComponents<Component>().Select((component => (Object)component)).ToList();
            Components.Add(gameObject);
        }

        public static Component DefaultComponent(GameObject go)
        {
            if (go.GetComponent<ScrollRect>()) return go.GetComponent<ScrollRect>();
            if (go.GetComponent<InputField>()) return go.GetComponent<InputField>();

            // text mesh pro supported
            if (go.GetComponent("TMPro.TextMeshProUGUI")) return go.GetComponent("TMPro.TextMeshProUGUI");
            if (go.GetComponent("TMPro.TextMeshPro")) return go.GetComponent("TMPro.TextMeshPro");
            if (go.GetComponent("TMPro.TMP_InputField")) return go.GetComponent("TMPro.TMP_InputField");

            // ugui bind
            if (go.GetComponent<Dropdown>()) return go.GetComponent<Dropdown>();
            if (go.GetComponent<Button>()) return go.GetComponent<Button>();
            if (go.GetComponent<Text>()) return go.GetComponent<Text>();
            if (go.GetComponent<RawImage>()) return go.GetComponent<RawImage>();
            if (go.GetComponent<Toggle>()) return go.GetComponent<Toggle>();
            if (go.GetComponent<Slider>()) return go.GetComponent<Slider>();
            if (go.GetComponent<Scrollbar>()) return go.GetComponent<Scrollbar>();
            if (go.GetComponent<Image>()) return go.GetComponent<Image>();
            if (go.GetComponent<ToggleGroup>()) return go.GetComponent<ToggleGroup>();

            // other
            if (go.GetComponent<Rigidbody2D>()) return go.GetComponent<Rigidbody2D>();
            if (go.GetComponent<BoxCollider2D>()) return go.GetComponent<BoxCollider2D>();
            if (go.GetComponent<CircleCollider2D>()) return go.GetComponent<CircleCollider2D>();
            if (go.GetComponent<Collider2D>()) return go.GetComponent<Collider2D>();
            if (go.GetComponent<Animator>()) return go.GetComponent<Animator>();
            if (go.GetComponent<Canvas>()) return go.GetComponent<Canvas>();
            if (go.GetComponent<Camera>()) return go.GetComponent<Camera>();
            if (go.GetComponent<RectTransform>()) return go.GetComponent<RectTransform>();
            if (go.GetComponent<Transform>()) return go.GetComponent<Transform>();
            if (go.GetComponent<MeshRenderer>()) return go.GetComponent<MeshRenderer>();
            if (go.GetComponent<SpriteRenderer>()) return go.GetComponent<SpriteRenderer>();
            return null;
        }
    }
}
#endif
