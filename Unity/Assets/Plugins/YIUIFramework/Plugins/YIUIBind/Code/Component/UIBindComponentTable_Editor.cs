#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using ET;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace YIUIFramework
{
    //Editor
    public sealed partial class UIBindComponentTable
    {
        [GUIColor(1, 1, 0)]
        [Button("刷新组件", 30)]
        [PropertyOrder(-100)]
        [ShowIf("@UIOperationHelper.CommonShowIf()")]
        internal void RefreshAllComponent()
        {
            if (m_AllBindDic == null)
            {
                m_AllBindDic = new Dictionary<string, Object>();
            }

            m_AllBindDic.Clear();

            List<UIMark> collectMarks = new();
            List<UIMark> ignoreChildrenMarks = new();
            RecursionGetCollectUI(this.transform, ref collectMarks, ref ignoreChildrenMarks);
            List<Transform> ignoreTrans = new();
            foreach (var ignoreChild in ignoreChildrenMarks)
            {
                ignoreChild.transform.GetAllChildRecursion(out var c);
                ignoreTrans.AddRange(c);
            }

            foreach (var ui in collectMarks)
            {
                if (ui.IgnoreSelf)
                {
                    ignoreTrans.Add(ui.transform);
                }
                else
                {
                    m_AllBindDic.Add(ui.FieldName, ui.CurComponent);
                }
            }

            transform.GetAllChildRecursion(out var children);
            children.Add(this.transform);
            foreach (var child in children)
            {
                // 忽略 UIMark.IgnoreChild 的子物体
                if (ignoreTrans.Count > 0)
                {
                    if (ignoreTrans.Contains(child))
                        continue;
                }
                
                if (child.GetComponent<UIBindCDETable>() != null)
                {
                }

                // 根据前缀收集组件
                foreach (var prefix in autoCollectPrefix)
                {
                    if (child.name.ToLower().StartsWith(prefix.Key) && child.GetComponent<UIMark>() == null)
                    {
                        Object component = null;
                        foreach (var com in prefix.Value)
                        {
                            if (com == typeof(GameObject))
                            {
                                component = child.gameObject;
                                break;
                            }
                            else if (child.GetComponent(com) != null)
                            {
                                component = child.GetComponent(com);
                                break;
                            }
                        }

                        if (component == null)
                        {
                            component = child;
                        }

                        m_AllBindDic.Add(child.name.LowercaseFirst(), component);
                        break;
                    }
                }

                // 根据组件收集
                foreach (var component in autoCollectComponent)
                {
                    if (child.GetComponent(component) != null)
                    {
                        var key = child.name.LowercaseFirst();
                        if (this.m_AllBindDic.ContainsKey(key))
                        {
                            Debug.LogError($"存在相同名字的UI组件，请检查命名是否有重复！ {key}", child.gameObject);
                        }
                        else
                        {
                            m_AllBindDic.Add(child.name.LowercaseFirst(), child.GetComponent(component));
                        }

                        break;
                    }
                }
            }
        }

        private void RecursionGetCollectUI(Transform parent, ref List<UIMark> collectMarks, ref List<UIMark> ignoreChildrenMarks)
        {
            var uiMarks = parent.GetComponents<UIMark>();
            bool ignoreChild = false;
            foreach (var uiMark in uiMarks)
            {
                if (uiMark != null)
                {
                    collectMarks.Add(uiMark);

                    if (uiMark.IgnoreChild)
                    {
                        ignoreChildrenMarks.Add(uiMark);
                        ignoreChild = true;
                    }
                }
            }

            if (ignoreChild)
            {
                return;
            }

            foreach (Transform child in parent)
            {
                this.RecursionGetCollectUI(child, ref collectMarks, ref ignoreChildrenMarks);
            }
        }

        [NonSerialized]
        private static Dictionary<string, List<Type>> autoCollectPrefix = new Dictionary<string, List<Type>>()
        {
            { "txt", new() { typeof(Text), typeof(TextMeshProUGUI) } },
            { "img", new() { typeof(Image) } },
            { "trans", new() { typeof(RectTransform), typeof(Transform) } },
            { "go", new() { typeof(GameObject) } }
        };

        private static List<Type> autoCollectComponent = new List<Type>()
        {
            typeof(LoopScrollRect),
            typeof(Button),
            typeof(InputField),
            typeof(Toggle),
            typeof(Dropdown),
            typeof(Slider),
            typeof(TMP_InputField)
        };

        internal static bool WouldAutoCollect(Transform child)
        {
            if (child == null)
            {
                return false;
            }

            string lowerName = child.name.ToLower();
            foreach (var prefix in autoCollectPrefix)
            {
                if (lowerName.StartsWith(prefix.Key))
                {
                    return true;
                }
            }

            foreach (var component in autoCollectComponent)
            {
                if (child.GetComponent(component) != null)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// 绑定数据对应关系
    /// </summary>
    [Serializable]
    [HideLabel]
    [HideReferenceObjectPicker]
    internal class UIBindPairData
    {
        [LabelText("名称")]
        public string Name;

        [LabelText("对象")]
        public Object Component;
    }
}
#endif