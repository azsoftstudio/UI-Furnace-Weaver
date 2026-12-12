using System;
using System.Collections.Generic;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UGUI = UnityEngine.UI;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal static class UIWBuildExecutor
    {
        private sealed class BuildContext
        {
            public UIWDocument Document;
            public Scene Scene;
            public Dictionary<string, GameObject> Objects;
            public Dictionary<string, Sprite> Sprites;
            public Dictionary<string, List<object>> PreparedComponents;
            public bool ApplyCanvas;
        }

        internal static bool TryCreateSteps(UIWDocument document, Scene targetScene, HashSet<string> selected,
            out List<UIWBuildStep> steps, out string error)
        {
            return TryCreateSteps(document, targetScene, selected, null, out steps, out error);
        }

        internal static bool TryCreateSteps(UIWDocument document, Scene targetScene, HashSet<string> selected,
            Dictionary<string, UnityEngine.Object> sceneReferenceAssignments, out List<UIWBuildStep> steps, out string error)
        {
            steps = new List<UIWBuildStep>();
            error = null;
            if (document == null || targetScene != SceneManager.GetActiveScene() || !targetScene.IsValid() || !targetScene.isLoaded)
            {
                error = "The target scene changed or is no longer loaded. Analyze the document again before building.";
                return false;
            }
            if (document.schemaVersion == 4)
            {
                return UIWBuildExecutorV4.TryCreateSteps(document, targetScene, selected, sceneReferenceAssignments, out steps, out error);
            }
            if (selected == null || selected.Count == 0)
            {
                error = "Select at least one proposed change before building.";
                return false;
            }

            var selectedElementIds = new HashSet<string>(StringComparer.Ordinal);
            bool applyCanvas = selected.Contains("canvas:" + document.canvas.id);
            for (int i = 0; i < document.elements.Count; i++)
                if (selected.Contains("element:" + document.elements[i].id)) selectedElementIds.Add(document.elements[i].id);

            var filtered = CreateSelectedComponentDocument(document, selected);
            Dictionary<string, List<object>> prepared;
            if (!UIWScriptBinder.TryPrepare(filtered, out prepared, out error)) return false;

            var sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                if (!selectedElementIds.Contains(element.id) || element.type != "Image") continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(element.spritePath);
                if (sprite == null)
                {
                    error = "Image '" + ElementName(element) + "' could not load Sprite '" + element.spritePath + "'. No scene changes were made.";
                    return false;
                }
                sprites.Add(element.id, sprite);
            }

            var context = new BuildContext
            {
                Document = document,
                Scene = targetScene,
                Objects = FindExistingObjects(targetScene),
                Sprites = sprites,
                PreparedComponents = prepared,
                ApplyCanvas = applyCanvas
            };

            if (applyCanvas)
                steps.Add(new UIWBuildStep { DisplayName = "Set up Canvas and reference-resolution scaling", Apply = () => ApplyCanvas(context) });

            if (selectedElementIds.Count > 0)
                steps.Add(new UIWBuildStep { DisplayName = "Create or find selected UI objects", Apply = () => EnsureSelectedObjects(context, selectedElementIds) });

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                if (!selectedElementIds.Contains(element.id)) continue;
                UIWElement captured = element;
                steps.Add(new UIWBuildStep
                {
                    DisplayName = "Apply " + captured.type + ": " + ElementName(captured),
                    Apply = () => ApplyElement(context, captured)
                });
            }

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                List<object> components;
                if (!selectedElementIds.Contains(element.id) || !prepared.TryGetValue(element.id, out components) || components.Count == 0) continue;
                UIWElement captured = element;
                steps.Add(new UIWBuildStep
                {
                    DisplayName = "Attach selected components to " + ElementName(captured),
                    Apply = () => UIWScriptBinder.AddComponents(context.Objects[captured.id], components)
                });
            }

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                List<object> components;
                if (!selectedElementIds.Contains(element.id) || !prepared.TryGetValue(element.id, out components) || components.Count == 0) continue;
                UIWElement captured = element;
                steps.Add(new UIWBuildStep
                {
                    DisplayName = "Configure selected components on " + ElementName(captured),
                    Apply = () => UIWScriptBinder.ApplyFields(context.Objects[captured.id], components, context.Objects)
                });
            }

            if (steps.Count == 0)
            {
                error = "The selected changes contain no scene operations that this build phase can apply.";
                return false;
            }
            return true;
        }

        private static UIWDocument CreateSelectedComponentDocument(UIWDocument source, HashSet<string> selected)
        {
            var filtered = new UIWDocument
            {
                format = source.format,
                schemaVersion = source.schemaVersion,
                version = source.version,
                name = source.name,
                canvas = new UIWCanvas
                {
                    id = source.canvas.id,
                    referenceWidth = source.canvas.referenceWidth,
                    referenceHeight = source.canvas.referenceHeight
                },
                elements = new List<UIWElement>(source.elements.Count)
            };
            for (int i = 0; i < source.elements.Count; i++)
            {
                UIWElement original = source.elements[i];
                var element = new UIWElement
                {
                    id = original.id,
                    parentId = original.parentId,
                    type = original.type,
                    name = original.name,
                    buildGroup = original.buildGroup,
                    text = original.text,
                    fontSize = original.fontSize,
                    positionX = original.positionX,
                    positionY = original.positionY,
                    width = original.width,
                    height = original.height,
                    color = original.color == null ? null : (float[])original.color.Clone(),
                    spritePath = original.spritePath,
                    scripts = FilterConfigs(original, original.scripts, "script", selected),
                    components = FilterConfigs(original, original.components, "component", selected)
                };
                filtered.elements.Add(element);
            }
            return filtered;
        }

        private static List<UIWComponentConfig> FilterConfigs(UIWElement element, List<UIWComponentConfig> configs, string listName, HashSet<string> selected)
        {
            var filtered = new List<UIWComponentConfig>();
            if (configs == null) return filtered;
            for (int i = 0; i < configs.Count; i++)
            {
                UIWComponentConfig config = configs[i];
                if (config == null) continue;
                string operationId = "configured:" + element.id + ":" + listName + ":" + config.className;
                if (selected.Contains(operationId)) filtered.Add(config);
            }
            return filtered;
        }

        private static Dictionary<string, GameObject> FindExistingObjects(Scene scene)
        {
            var objects = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            UIWElementIdentity[] identities = Resources.FindObjectsOfTypeAll<UIWElementIdentity>();
            for (int i = 0; i < identities.Length; i++)
            {
                UIWElementIdentity identity = identities[i];
                if (identity == null || string.IsNullOrWhiteSpace(identity.Id) || identity.gameObject.scene != scene) continue;
                if (!objects.ContainsKey(identity.Id)) objects.Add(identity.Id, identity.gameObject);
            }
            return objects;
        }

        private static void ApplyCanvas(BuildContext context)
        {
            UIWCanvas definition = context.Document.canvas;
            GameObject gameObject;
            Canvas canvas;
            if (context.Objects.TryGetValue(definition.id, out gameObject))
            {
                canvas = gameObject.GetComponent<Canvas>();
                if (canvas == null) canvas = Undo.AddComponent<Canvas>(gameObject);
                Undo.RecordObject(gameObject, "Update UIWeaver Canvas");
                Undo.RecordObject(gameObject.transform, "Update UIWeaver Canvas Transform");
                Undo.RecordObject(canvas, "Update UIWeaver Canvas");
            }
            else
            {
                gameObject = new GameObject("UIW_Canvas", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(gameObject, context.Scene);
                Undo.RegisterCreatedObjectUndo(gameObject, "Create UIWeaver Canvas");
                canvas = Undo.AddComponent<Canvas>(gameObject);
                UIWElementIdentity identity = Undo.AddComponent<UIWElementIdentity>(gameObject);
                identity.Id = definition.id;
                context.Objects.Add(definition.id, gameObject);
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            gameObject.transform.localPosition = Vector3.zero;
            gameObject.transform.localRotation = Quaternion.identity;
            gameObject.transform.localScale = Vector3.one;
            UGUI.CanvasScaler scaler = gameObject.GetComponent<UGUI.CanvasScaler>();
            if (scaler == null) scaler = Undo.AddComponent<UGUI.CanvasScaler>(gameObject);
            Undo.RecordObject(scaler, "Update UIWeaver Canvas Scaler");
            scaler.uiScaleMode = UGUI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(definition.referenceWidth, definition.referenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            if (gameObject.GetComponent<UGUI.GraphicRaycaster>() == null) Undo.AddComponent<UGUI.GraphicRaycaster>(gameObject);
        }

        private static void EnsureSelectedObjects(BuildContext context, HashSet<string> selectedElementIds)
        {
            for (int i = 0; i < context.Document.elements.Count; i++)
            {
                UIWElement element = context.Document.elements[i];
                if (!selectedElementIds.Contains(element.id) || context.Objects.ContainsKey(element.id)) continue;
                GameObject gameObject = new GameObject(ElementName(element), typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(gameObject, context.Scene);
                Undo.RegisterCreatedObjectUndo(gameObject, "Create UIWeaver Element");
                UIWElementIdentity identity = Undo.AddComponent<UIWElementIdentity>(gameObject);
                identity.Id = element.id;
                context.Objects.Add(element.id, gameObject);
            }
        }

        private static void ApplyElement(BuildContext context, UIWElement element)
        {
            GameObject gameObject = context.Objects[element.id];
            Transform parent = context.Objects[context.Document.canvas.id].transform;
            if (!string.IsNullOrEmpty(element.parentId)) parent = context.Objects[element.parentId].transform;
            Undo.RecordObject(gameObject, "Update UIWeaver Element");
            Undo.RecordObject(gameObject.transform, "Update UIWeaver Element Layout");
            Undo.SetTransformParent(gameObject.transform, parent, "Parent UIWeaver Element");
            gameObject.name = ElementName(element);

            RectTransform rect = gameObject.GetComponent<RectTransform>();
            if (rect == null) throw new InvalidOperationException("Owned object '" + gameObject.name + "' has no RectTransform and cannot be updated safely.");
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchoredPosition = new Vector2(element.positionX, element.positionY);
            rect.sizeDelta = new Vector2(element.width, element.height);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (element.type == "Text")
            {
                UGUI.Text text = gameObject.GetComponent<UGUI.Text>();
                if (text == null) text = Undo.AddComponent<UGUI.Text>(gameObject);
                Undo.RecordObject(text, "Update UIWeaver Text");
                text.text = element.text ?? string.Empty;
                text.font = font;
                text.fontSize = element.fontSize;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = ToColor(element.color);
                text.raycastTarget = false;
            }
            else if (element.type == "Image")
            {
                UGUI.Image image = gameObject.GetComponent<UGUI.Image>();
                if (image == null) image = Undo.AddComponent<UGUI.Image>(gameObject);
                Undo.RecordObject(image, "Update UIWeaver Image");
                image.sprite = context.Sprites[element.id];
                image.color = ToColor(element.color);
                image.raycastTarget = false;
            }
            else if (element.type == "Button")
            {
                UGUI.Button button = gameObject.GetComponent<UGUI.Button>();
                if (button == null) button = Undo.AddComponent<UGUI.Button>(gameObject);
                Undo.RecordObject(button, "Update UIWeaver Button");
                UGUI.Image background = gameObject.GetComponent<UGUI.Image>();
                if (background == null) background = Undo.AddComponent<UGUI.Image>(gameObject);
                Undo.RecordObject(background, "Update UIWeaver Button Graphic");
                background.color = ToColor(element.color);
                background.raycastTarget = true;
                button.targetGraphic = background;

                Transform labelTransform = gameObject.transform.Find("Label");
                GameObject labelObject;
                if (labelTransform == null)
                {
                    labelObject = new GameObject("Label", typeof(RectTransform));
                    Undo.RegisterCreatedObjectUndo(labelObject, "Create UIWeaver Button Label");
                    Undo.SetTransformParent(labelObject.transform, gameObject.transform, "Parent UIWeaver Button Label");
                }
                else labelObject = labelTransform.gameObject;
                RectTransform labelRect = labelObject.GetComponent<RectTransform>();
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                UGUI.Text label = labelObject.GetComponent<UGUI.Text>();
                if (label == null) label = Undo.AddComponent<UGUI.Text>(labelObject);
                Undo.RecordObject(label, "Update UIWeaver Button Label");
                label.text = element.text ?? string.Empty;
                label.font = font;
                label.fontSize = element.fontSize;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = Color.white;
                label.raycastTarget = false;
                label.enabled = !string.IsNullOrWhiteSpace(element.text);
            }
            EditorUtility.SetDirty(gameObject);
        }

        private static Color ToColor(float[] values)
        {
            return new Color(values[0], values[1], values[2], values[3]);
        }

        private static string ElementName(UIWElement element)
        {
            return string.IsNullOrWhiteSpace(element.name) ? element.type : element.name;
        }
    }
}
