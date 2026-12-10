using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEngine;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal static class UIWPreflightCommand
    {
        [MenuItem("Tools/UI Weaver/Document Builder")]
        private static void OpenWindow()
        {
            UIWPreflightWindow window = EditorWindow.GetWindow<UIWPreflightWindow>();
            window.titleContent = new GUIContent("UI Weaver");
            window.SetDocument(Selection.activeObject as TextAsset);
            window.Show();
        }
    }
}
