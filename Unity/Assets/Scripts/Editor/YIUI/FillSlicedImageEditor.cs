using UnityEngine;
using UnityEditor;
using UnityEditor.UI;
using YIUIFramework;

namespace YIUIFramework.Editor
{
    [CustomEditor(typeof(FillSlicedImage), true)]
    [CanEditMultipleObjects]
    public class FillSlicedImageEditor : ImageEditor
    {
        SerializedProperty m_Reverse;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Reverse = serializedObject.FindProperty("m_Reverse");
        }

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            serializedObject.Update();
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_Reverse, new GUIContent("反向填充(右到左)"));
            serializedObject.ApplyModifiedProperties();
        }
    }
}

