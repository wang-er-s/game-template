using System;
using System.Reflection;
using TMPro.EditorUtilities;
using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using UnityEngine.UI;
using YIUIFramework;

namespace ET
{
    [CustomEditor(typeof(CustomButton))]
    public class CustomButtonEditor : ButtonEditor
    {
        private SerializedProperty singleClickIntervalTime;
        private SerializedProperty doubleClickIntervalTime;
        private SerializedProperty longClickTime;
        private SerializedProperty longPressIntervalTime;
        private SerializedProperty clickSound;

        GUIStyle m_caption;

        GUIStyle caption
        {
            get
            {
                if (m_caption == null)
                {
                    m_caption = new GUIStyle { richText = true, alignment = TextAnchor.MiddleCenter };
                }

                return m_caption;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            singleClickIntervalTime = serializedObject.FindProperty("singleClickIntervalTime");
            doubleClickIntervalTime = serializedObject.FindProperty("doubleClickIntervalTime");
            longPressIntervalTime = serializedObject.FindProperty("longPressIntervalTime");
            longClickTime = serializedObject.FindProperty("longClickTime");
            clickSound = serializedObject.FindProperty("clickSound");
        }

        public override void OnInspectorGUI()
        {
            EditorGUILayout.LabelField("<b><color=white>Additional configs</color></b>", caption);
            EditorGUILayout.Space(5);
            EditorGUILayout.PropertyField(singleClickIntervalTime, new GUIContent("单击间隔时间(s)"));
            EditorGUILayout.PropertyField(doubleClickIntervalTime, new GUIContent("多少秒内算双击(s)"));
            EditorGUILayout.PropertyField(longClickTime, new GUIContent("超过多久算长按(s)"));
            EditorGUILayout.PropertyField(longPressIntervalTime, new GUIContent("按下状态,多久触发一次OnLongPress(s)"));
            EditorGUILayout.PropertyField(clickSound, new GUIContent("按键声音"));
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("<b><color=white>For original ScrollRect</color></b>", caption);
            serializedObject.ApplyModifiedProperties();
            base.OnInspectorGUI();
        }
    }
}