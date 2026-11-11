using System;
using System.Collections.Generic;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using UGUI = UnityEngine.UI;

namespace AZSoftStudio.UIWeaver.Editor
{
    // Legacy whole-document executor retained while Phase 4 replaces it with the reviewed-plan executor.
    // It is intentionally not menu-exposed, because it would bypass the review selection.
    public sealed class UIWBuildWindow : EditorWindow
    {
        private TextAsset source;
        private string status = "Choose a UIW JSON document, then click Build UI.";

        public void CreateGUI()
        {
            rootVisualElement.style.paddingLeft = 12;
            rootVisualElement.style.paddingRight = 12;
            rootVisualElement.style.paddingTop = 12;
            rootVisualElement.style.paddingBottom = 12;

            rootVisualElement.Add(new Label("Build native UGUI from a UIW JSON document."));
            ObjectField picker = new ObjectField("UIW Document") { objectType = typeof(TextAsset), allowSceneObjects = false };
            picker.value = source;
            picker.RegisterValueChangedCallback(evt => source = evt.newValue as TextAsset);
            rootVisualElement.Add(picker);

            Button buildButton = new Button(Build) { text = "Build UI" };
            buildButton.style.marginTop = 8;
            rootVisualElement.Add(buildButton);
            Label statusLabel = new Label(status) { name = "status" };
            statusLabel.style.whiteSpace = WhiteSpace.Normal;
            statusLabel.style.marginTop = 8;
            rootVisualElement.Add(statusLabel);
        }

        private void Build()
        {
            Label statusLabel = rootVisualElement.Q<Label>("status");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SetStatus(statusLabel, "Exit Play Mode before building UI so component fields are saved before runtime callbacks begin.", true);
                return;
            }
            if (source == null)
            {
                SetStatus(statusLabel, "Select a .json UIW document first.", true);
                return;
            }

            if (!UIWDocument.TryParse(source.text, out UIWDocument document, out string error))
            {
                SetStatus(statusLabel, error, true);
                return;
            }

            Dictionary<string, List<object>> preparedScripts;
            if (!UIWScriptBinder.TryPrepare(document, out preparedScripts, out error))
            {
                SetStatus(statusLabel, error, true);
                return;
            }

            Dictionary<string, Sprite> preparedSprites;
            if (!TryPrepareSprites(document, out preparedSprites, out error))
            {
                SetStatus(statusLabel, error, true);
                return;
            }

            try
            {
                Apply(document, preparedScripts, preparedSprites);
                SetStatus(statusLabel, "Built '" + document.name + "' from " + source.name + ".", false);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                SetStatus(statusLabel, "Build failed: " + exception.Message, true);
            }
        }

        private static bool TryPrepareSprites(UIWDocument document, out Dictionary<string, Sprite> sprites, out string error)
        {
            sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            error = null;
            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                if (element.type != "Image") continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(element.spritePath);
                if (sprite == null)
                {
                    error = "Image '" + element.id + "' spritePath '" + element.spritePath + "' could not be loaded as a Sprite asset.";
                    return false;
                }
                sprites.Add(element.id, sprite);
            }
            return true;
        }

        private static void Apply(UIWDocument document, Dictionary<string, List<object>> preparedScripts, Dictionary<string, Sprite> preparedSprites)
        {
            Dictionary<string, GameObject> existing = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            UIWElementIdentity[] identities = Resources.FindObjectsOfTypeAll<UIWElementIdentity>();
            for (int i = 0; i < identities.Length; i++)
            {
                UIWElementIdentity identity = identities[i];
                if (identity == null || !identity.gameObject.scene.IsValid() || identity.Id == null) continue;
                if (identity.gameObject.scene != SceneManager.GetActiveScene()) continue;
                if (!existing.ContainsKey(identity.Id)) existing.Add(identity.Id, identity.gameObject);
            }

            Canvas canvas;
            GameObject canvasObject;
            if (existing.TryGetValue(document.canvas.id, out canvasObject))
            {
                canvas = canvasObject.GetComponent<Canvas>();
                if (canvas == null) canvas = Undo.AddComponent<Canvas>(canvasObject);
                Undo.RecordObject(canvas, "Update UIWeaver Canvas");
                Undo.RecordObject(canvasObject.transform, "Update UIWeaver Canvas");
            }
            else
            {
                canvasObject = new GameObject("UIW_Canvas", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(canvasObject, "Create UIWeaver Canvas");
                canvas = Undo.AddComponent<Canvas>(canvasObject);
                Undo.AddComponent<UGUI.CanvasScaler>(canvasObject);
                Undo.AddComponent<UGUI.GraphicRaycaster>(canvasObject);
                UIWElementIdentity canvasIdentity = Undo.AddComponent<UIWElementIdentity>(canvasObject);
                canvasIdentity.Id = document.canvas.id;
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.transform.localPosition = Vector3.zero;
            canvasObject.transform.localRotation = Quaternion.identity;
            canvasObject.transform.localScale = Vector3.one;
            UGUI.CanvasScaler scaler = canvasObject.GetComponent<UGUI.CanvasScaler>();
            if (scaler == null) scaler = Undo.AddComponent<UGUI.CanvasScaler>(canvasObject);
            Undo.RecordObject(scaler, "Update UIWeaver Canvas Scaler");
            scaler.uiScaleMode = UGUI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(document.canvas.referenceWidth, document.canvas.referenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            if (canvasObject.GetComponent<UGUI.GraphicRaycaster>() == null) Undo.AddComponent<UGUI.GraphicRaycaster>(canvasObject);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                GameObject elementObject;
                bool isNew = !existing.TryGetValue(element.id, out elementObject);
                if (isNew)
                {
                    elementObject = new GameObject(string.IsNullOrEmpty(element.name) ? element.type : element.name, typeof(RectTransform));
                    Undo.RegisterCreatedObjectUndo(elementObject, "Create UIWeaver Element");
                    Undo.AddComponent<UIWElementIdentity>(elementObject).Id = element.id;
                    existing.Add(element.id, elementObject);
                }

                Transform parent = canvas.transform;
                if (!string.IsNullOrEmpty(element.parentId) && existing.TryGetValue(element.parentId, out GameObject parentObject))
                    parent = parentObject.transform;
                Undo.RecordObject(elementObject.transform, "Update UIWeaver Element Layout");
                Undo.RecordObject(elementObject, "Update UIWeaver Element");
                Undo.SetTransformParent(elementObject.transform, parent, "Parent UIWeaver Element");
                elementObject.name = string.IsNullOrEmpty(element.name) ? element.type : element.name;
                RectTransform rect = elementObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.localRotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                rect.anchoredPosition = new Vector2(element.positionX, element.positionY);
                rect.sizeDelta = new Vector2(element.width, element.height);

                if (element.type == "Text")
                {
                    UnityEngine.UI.Text label = elementObject.GetComponent<UnityEngine.UI.Text>();
                    if (label == null) label = Undo.AddComponent<UnityEngine.UI.Text>(elementObject);
                    Undo.RecordObject(label, "Update UIWeaver Text");
                    label.text = element.text ?? string.Empty;
                    label.font = font;
                    label.fontSize = element.fontSize;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.color = ToColor(element.color);
                    label.raycastTarget = false;
                }
                else if (element.type == "Image")
                {
                    UGUI.Image image = elementObject.GetComponent<UGUI.Image>();
                    if (image == null) image = Undo.AddComponent<UGUI.Image>(elementObject);
                    Undo.RecordObject(image, "Update UIWeaver Image");
                    image.sprite = preparedSprites[element.id];
                    image.color = ToColor(element.color);
                    image.raycastTarget = false;
                }
                else if (element.type == "Button")
                {
                    UnityEngine.UI.Button button = elementObject.GetComponent<UnityEngine.UI.Button>();
                    if (button == null) button = Undo.AddComponent<UnityEngine.UI.Button>(elementObject);
                    UnityEngine.UI.Image background = elementObject.GetComponent<UnityEngine.UI.Image>();
                    if (background == null) background = Undo.AddComponent<UnityEngine.UI.Image>(elementObject);
                    Undo.RecordObject(background, "Update UIWeaver Button");
                    background.color = ToColor(element.color);
                    background.raycastTarget = true;
                    button.targetGraphic = background;

                    Transform labelTransform = elementObject.transform.Find("Label");
                    GameObject labelObject;
                    if (labelTransform == null)
                    {
                        labelObject = new GameObject("Label", typeof(RectTransform));
                        Undo.RegisterCreatedObjectUndo(labelObject, "Create UIWeaver Button Label");
                        labelObject.transform.SetParent(elementObject.transform, false);
                    }
                    else labelObject = labelTransform.gameObject;
                    RectTransform labelRect = labelObject.GetComponent<RectTransform>();
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = Vector2.one;
                    labelRect.offsetMin = Vector2.zero;
                    labelRect.offsetMax = Vector2.zero;
                    UnityEngine.UI.Text label = labelObject.GetComponent<UnityEngine.UI.Text>();
                    if (label == null) label = Undo.AddComponent<UnityEngine.UI.Text>(labelObject);
                    Undo.RecordObject(label, "Update UIWeaver Button Label");
                    label.text = element.text ?? string.Empty;
                    label.font = font;
                    label.fontSize = element.fontSize;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.color = Color.white;
                    label.raycastTarget = false;
                    label.enabled = !string.IsNullOrWhiteSpace(element.text);
                }
                EditorUtility.SetDirty(elementObject);
            }

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                List<object> scripts;
                if (preparedScripts.TryGetValue(element.id, out scripts))
                    UIWScriptBinder.Apply(existing[element.id], scripts, existing);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        private static Color ToColor(float[] values)
        {
            return new Color(values[0], values[1], values[2], values[3]);
        }

        private void SetStatus(Label label, string message, bool isError)
        {
            status = message;
            if (label != null) label.text = message;
            if (isError) Debug.LogError("UIWeaver: " + message);
            else Debug.Log("UIWeaver: " + message);
        }
    }
}
