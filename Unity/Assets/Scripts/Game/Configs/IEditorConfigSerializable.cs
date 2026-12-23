#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace ET
{
    public interface IEditorConfigSerializable
    {
        void OnBeforeSerialize();
        void OnAfterDeserialize();
    }

    public static class EditorConfigSerializableExtension
    {
        public static void CopyMsg(this IEditorConfigSerializable self, string msg)
        {
            GUIUtility.systemCopyBuffer = msg;
            try
            {
                EditorWindow.focusedWindow.ShowNotification(new GUIContent("已复制到剪切板"));
            }
            catch (Exception)
            {
            }
        }
    }
}
#endif
