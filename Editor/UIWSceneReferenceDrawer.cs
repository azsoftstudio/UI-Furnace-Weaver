using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEngine;

namespace AZSoftStudio.UIWeaver.Editor
{
    [CustomPropertyDrawer(typeof(UIWSceneReference))]
    public sealed class UIWSceneReferenceDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty pathProperty = property.FindPropertyRelative("scenePath");
            if (pathProperty == null)
            {
                EditorGUI.LabelField(position, label.text, "UIWSceneReference is missing its scenePath field.");
                return;
            }

            SceneAsset currentScene = string.IsNullOrEmpty(pathProperty.stringValue)
                ? null
                : AssetDatabase.LoadAssetAtPath<SceneAsset>(pathProperty.stringValue);

            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.BeginChangeCheck();
            SceneAsset selectedScene = (SceneAsset)EditorGUI.ObjectField(position, label, currentScene, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck())
                pathProperty.stringValue = selectedScene == null ? string.Empty : AssetDatabase.GetAssetPath(selectedScene);
            EditorGUI.EndProperty();
        }
    }
}
