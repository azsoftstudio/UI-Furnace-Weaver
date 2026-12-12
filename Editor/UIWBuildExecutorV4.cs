using System;
using System.Collections.Generic;
using System.Globalization;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UGUI = UnityEngine.UI;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal static class UIWBuildExecutorV4
    {
        private sealed class BuildContext
        {
            public Scene Scene;
            public UIWJsonValue Objects;
            public UIWJsonValue Events;
            public Dictionary<string, UnityEngine.Object> SceneReferenceAssignments;
            public readonly Dictionary<string, GameObject> GameObjects = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            public readonly Dictionary<string, Component> Components = new Dictionary<string, Component>(StringComparer.Ordinal);
            public readonly HashSet<string> SelectedObjectIds = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> SelectedComponentIds = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> SelectedEventIds = new HashSet<string>(StringComparer.Ordinal);
        }

        internal static bool TryCreateSteps(UIWDocument document, Scene scene, HashSet<string> selected,
            Dictionary<string, UnityEngine.Object> sceneReferenceAssignments,
            out List<UIWBuildStep> steps, out string error)
        {
            steps = new List<UIWBuildStep>();
            error = null;
            if (document == null || document.schema4 == null || document.schema4.Root == null ||
                !scene.IsValid() || !scene.isLoaded || scene != SceneManager.GetActiveScene())
            {
                error = "The schema 4 document or target Scene is no longer available. Analyze again before building.";
                return false;
            }
            if (selected == null || selected.Count == 0)
            {
                error = "Select at least one proposed change before building.";
                return false;
            }

            var context = new BuildContext { Scene = scene, Objects = document.schema4.Root.Get("objects"), Events = document.schema4.Root.Get("events"), SceneReferenceAssignments = sceneReferenceAssignments };
            for (int i = 0; i < context.Objects.Items.Count; i++)
            {
                UIWJsonValue obj = context.Objects.Items[i];
                string id = obj.Get("id").Scalar;
                string operationId = (obj.Has("canvas") && id == document.canvas.id ? "canvas:" : "element:") + id;
                if (selected.Contains(operationId)) context.SelectedObjectIds.Add(id);
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    string componentId = components.Items[c].Get("id").Scalar;
                    if (selected.Contains("v4-component:" + componentId)) context.SelectedComponentIds.Add(componentId);
                }
            }
            UIWJsonValue events = document.schema4.Root.Get("events");
            if (events != null)
                for (int i = 0; i < events.Items.Count; i++)
                {
                    string eventId = ReadString(events.Items[i].Get("id"));
                    if (selected.Contains("v4-event:" + eventId)) context.SelectedEventIds.Add(eventId);
                }
            if (context.SelectedObjectIds.Count == 0 && context.SelectedComponentIds.Count == 0 && context.SelectedEventIds.Count == 0)
            {
                error = "The selected review changes do not contain a schema 4 object or Component operation.";
                return false;
            }

            if (!ValidateReferences(context, out error)) return false;
            steps.Add(new UIWBuildStep
            {
                DisplayName = "Find or create selected schema 4 GameObjects",
                Apply = () => FindAndCreateObjects(context)
            });
            steps.Add(new UIWBuildStep
            {
                DisplayName = "Apply RectTransforms and Canvas settings",
                Apply = () => ApplyObjects(context)
            });
            steps.Add(new UIWBuildStep
            {
                DisplayName = "Attach selected Components",
                Apply = () => AttachComponents(context)
            });
            steps.Add(new UIWBuildStep
            {
                DisplayName = "Set selected Component properties",
                Apply = () => ApplyComponentProperties(context)
            });
            if (context.SelectedEventIds.Count > 0)
                steps.Add(new UIWBuildStep
                {
                    DisplayName = "Add selected UnityEvent listeners",
                    Apply = () => ApplyEventBindings(context)
                });
            return true;
        }

        private static bool ValidateReferences(BuildContext context, out string error)
        {
            error = null;
            for (int i = 0; i < context.Objects.Items.Count; i++)
            {
                UIWJsonValue obj = context.Objects.Items[i];
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue component = components.Items[c];
                    string componentId = component.Get("id").Scalar;
                    if (!context.SelectedComponentIds.Contains(componentId)) continue;
                    Type componentType;
                    string resolveError;
                    if (!UIWScriptBinder.TryResolveComponentType(component.Get("type").Scalar, out componentType, out resolveError))
                    {
                        error = resolveError;
                        return false;
                    }
                    for (int p = 0; p < component.Get("properties").Items.Count; p++)
                    {
                        UIWJsonValue value = component.Get("properties").Items[p].Get("value");
                        if (!ValidateAssetReferences(value, out error)) return false;
                    }
                }
            }
            if (context.Events != null)
                for (int i = 0; i < context.Events.Items.Count; i++)
                {
                    UIWJsonValue binding = context.Events.Items[i];
                    if (!context.SelectedEventIds.Contains(ReadString(binding.Get("id")))) continue;
                    if (!ValidateAssetReferences(binding.Get("argument"), out error)) return false;
                }
            return true;
        }

        internal static bool ValidateAssetReferences(UIWJsonValue value, out string error)
        {
            error = null;
            if (value == null) return true;
            if (value.Kind == UIWJsonValue.ValueKind.Object && value.Has("$asset"))
            {
                UIWJsonValue asset = value.Get("$asset");
                string guid = ReadString(asset.Get("guid"));
                string path = AssetDatabase.GUIDToAssetPath(guid);
                bool found = false;
                if (!string.IsNullOrEmpty(path))
                {
                    string fileId = ReadString(asset.Get("fileId"));
                    UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                    for (int i = 0; i < assets.Length; i++)
                    {
                        if (assets[i] == null) continue;
                        string assetGuid; long localId;
                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assets[i], out assetGuid, out localId) &&
                            string.Equals(assetGuid, guid, StringComparison.OrdinalIgnoreCase) &&
                            localId.ToString(CultureInfo.InvariantCulture) == fileId) { found = true; break; }
                    }
                }
                if (!found)
                {
                    error = "Asset reference GUID '" + guid + "' could not be resolved. No Scene changes were made.";
                    return false;
                }
            }
            else if (value.Kind == UIWJsonValue.ValueKind.Object && value.Has("$builtinAsset"))
            {
                UIWJsonValue asset = value.Get("$builtinAsset");
                Type type = ResolveUnityType(ReadString(asset.Get("type")));
                if (type == null || Resources.Load(ReadString(asset.Get("resourcePath")), type) == null)
                {
                    error = "Built-in asset '" + ReadString(asset.Get("resourcePath")) + "' could not be loaded. No Scene changes were made.";
                    return false;
                }
            }
            if (value.Kind == UIWJsonValue.ValueKind.Object)
                for (int i = 0; i < value.Properties.Count; i++) if (!ValidateAssetReferences(value.Properties[i].Value, out error)) return false;
            if (value.Kind == UIWJsonValue.ValueKind.Array)
                for (int i = 0; i < value.Items.Count; i++) if (!ValidateAssetReferences(value.Items[i], out error)) return false;
            return true;
        }

        private static void FindAndCreateObjects(BuildContext context)
        {
            UIWElementIdentity[] identities = Resources.FindObjectsOfTypeAll<UIWElementIdentity>();
            for (int i = 0; i < identities.Length; i++)
            {
                UIWElementIdentity marker = identities[i];
                if (marker != null && marker.gameObject.scene == context.Scene && !string.IsNullOrEmpty(marker.Id) && !context.GameObjects.ContainsKey(marker.Id))
                    context.GameObjects.Add(marker.Id, marker.gameObject);
            }
            for (int i = 0; i < context.Objects.Items.Count; i++)
            {
                UIWJsonValue obj = context.Objects.Items[i];
                string id = ReadString(obj.Get("id"));
                if (!context.SelectedObjectIds.Contains(id)) continue;
                GameObject target;
                if (!context.GameObjects.TryGetValue(id, out target))
                {
                    target = new GameObject(ReadString(obj.Get("name")), typeof(RectTransform));
                    SceneManager.MoveGameObjectToScene(target, context.Scene);
                    Undo.RegisterCreatedObjectUndo(target, "Create UIWeaver GameObject");
                    UIWElementIdentity identity = Undo.AddComponent<UIWElementIdentity>(target);
                    identity.Id = id;
                    context.GameObjects.Add(id, target);
                }
                if (target.GetComponent<RectTransform>() == null)
                    throw new InvalidOperationException("GameObject '" + target.name + "' has no RectTransform and could not be updated safely.");
            }
            // Component operations require their owner object to be part of the same reviewed selection.
            for (int i = 0; i < context.Objects.Items.Count; i++)
            {
                UIWJsonValue obj = context.Objects.Items[i];
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                    if (context.SelectedComponentIds.Contains(ReadString(components.Items[c].Get("id"))) && !context.GameObjects.ContainsKey(ReadString(obj.Get("id"))))
                        throw new InvalidOperationException("The selected Component requires its owner GameObject to be included in the review.");
            }
        }

        private static void ApplyObjects(BuildContext context)
        {
            // Create/find all selected objects first, then parent them. Input array order is not significant.
            var ordered = new List<UIWJsonValue>(context.Objects.Items);
            ordered.Sort((a, b) => CompareSibling(a, b));
            for (int i = 0; i < ordered.Count; i++)
            {
                UIWJsonValue obj = ordered[i];
                string id = ReadString(obj.Get("id"));
                if (!context.SelectedObjectIds.Contains(id)) continue;
                GameObject target = context.GameObjects[id];
                UIWJsonValue parentValue = obj.Get("parentId");
                Transform parent = null;
                if (parentValue != null && parentValue.Kind == UIWJsonValue.ValueKind.String)
                {
                    string parentId = ReadString(parentValue);
                    if (!context.GameObjects.TryGetValue(parentId, out GameObject parentObject))
                        throw new InvalidOperationException("Parent GameObject '" + parentId + "' is not included in the selected build changes.");
                    parent = parentObject.transform;
                }
                Undo.RecordObject(target, "Update UIWeaver GameObject");
                Undo.RecordObject(target.transform, "Update UIWeaver RectTransform");
                if (target.transform.parent != parent) Undo.SetTransformParent(target.transform, parent, "Parent UIWeaver GameObject");
                target.name = ReadString(obj.Get("name"));
                target.SetActive(obj.Get("active").Scalar == "true");
                target.transform.SetSiblingIndex(ReadInt(obj.Get("siblingIndex")));
                ApplyRectTransform(target.GetComponent<RectTransform>(), obj.Get("rectTransform"));
                if (obj.Has("canvas")) ApplyCanvas(context, target, obj.Get("canvas"));
                EditorUtility.SetDirty(target);
            }
        }

        private static int CompareSibling(UIWJsonValue a, UIWJsonValue b)
        {
            int byParent = string.Compare(ReadString(a.Get("parentId")), ReadString(b.Get("parentId")), StringComparison.Ordinal);
            return byParent != 0 ? byParent : ReadInt(a.Get("siblingIndex")).CompareTo(ReadInt(b.Get("siblingIndex")));
        }

        private static void ApplyRectTransform(RectTransform rect, UIWJsonValue definition)
        {
            Undo.RecordObject(rect, "Set UIWeaver RectTransform");
            rect.anchorMin = ReadVector2(definition.Get("anchorMin"));
            rect.anchorMax = ReadVector2(definition.Get("anchorMax"));
            rect.pivot = ReadVector2(definition.Get("pivot"));
            rect.anchoredPosition3D = ReadVector3(definition.Get("anchoredPosition3D"));
            rect.localRotation = Quaternion.Euler(ReadVector3(definition.Get("localRotationEuler")));
            rect.localScale = ReadVector3(definition.Get("localScale"));
            if (ReadString(definition.Get("sizeMode")) == "offsets")
            {
                rect.offsetMin = ReadVector2(definition.Get("offsetMin"));
                rect.offsetMax = ReadVector2(definition.Get("offsetMax"));
            }
            else rect.sizeDelta = ReadVector2(definition.Get("sizeDelta"));
        }

        private static void ApplyCanvas(BuildContext context, GameObject target, UIWJsonValue definition)
        {
            Canvas canvas = target.GetComponent<Canvas>();
            if (canvas == null) canvas = Undo.AddComponent<Canvas>(target);
            Undo.RecordObject(canvas, "Set UIWeaver Canvas");
            string mode = ReadString(definition.Get("renderMode"));
            canvas.renderMode = mode == "screenSpaceCamera" ? RenderMode.ScreenSpaceCamera : mode == "worldSpace" ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            if (definition.Has("pixelPerfect")) canvas.pixelPerfect = definition.Get("pixelPerfect").Scalar == "true";
            if (definition.Has("planeDistance")) canvas.planeDistance = ReadFloat(definition.Get("planeDistance"));
            if (definition.Has("targetDisplay")) canvas.targetDisplay = ReadInt(definition.Get("targetDisplay"));
            UIWJsonValue sorting = definition.Get("sorting");
            if (sorting != null)
            {
                if (sorting.Has("layerName")) canvas.sortingLayerName = ReadString(sorting.Get("layerName"));
                if (sorting.Has("order")) canvas.sortingOrder = ReadInt(sorting.Get("order"));
                if (sorting.Has("overrideSorting")) canvas.overrideSorting = sorting.Get("overrideSorting").Scalar == "true";
            }
            UGUI.CanvasScaler scaler = target.GetComponent<UGUI.CanvasScaler>();
            if (scaler == null) scaler = Undo.AddComponent<UGUI.CanvasScaler>(target);
            Undo.RecordObject(scaler, "Set UIWeaver Canvas Scaler");
            UIWJsonValue scale = definition.Get("scaler");
            string scaleMode = ReadString(scale.Get("mode"));
            scaler.uiScaleMode = scaleMode == "scaleWithScreenSize" ? UGUI.CanvasScaler.ScaleMode.ScaleWithScreenSize :
                scaleMode == "constantPhysicalSize" ? UGUI.CanvasScaler.ScaleMode.ConstantPhysicalSize : UGUI.CanvasScaler.ScaleMode.ConstantPixelSize;
            SetIfPresent(scale, "scaleFactor", v => scaler.scaleFactor = ReadFloat(v));
            SetIfPresent(scale, "referencePixelsPerUnit", v => scaler.referencePixelsPerUnit = ReadFloat(v));
            SetIfPresent(scale, "referenceResolution", v => scaler.referenceResolution = ReadVector2(v));
            SetIfPresent(scale, "matchWidthOrHeight", v => scaler.matchWidthOrHeight = ReadFloat(v));
            SetIfPresent(scale, "fallbackScreenDpi", v => scaler.fallbackScreenDPI = ReadFloat(v));
            SetIfPresent(scale, "defaultSpriteDpi", v => scaler.defaultSpriteDPI = ReadFloat(v));
            SetIfPresent(scale, "dynamicPixelsPerUnit", v => scaler.dynamicPixelsPerUnit = ReadFloat(v));
            if (scale.Has("screenMatchMode"))
                scaler.screenMatchMode = (UGUI.CanvasScaler.ScreenMatchMode)Enum.Parse(typeof(UGUI.CanvasScaler.ScreenMatchMode), ReadString(scale.Get("screenMatchMode")), true);
            if (scale.Has("physicalUnit"))
                scaler.physicalUnit = (UGUI.CanvasScaler.Unit)Enum.Parse(typeof(UGUI.CanvasScaler.Unit), ReadString(scale.Get("physicalUnit")), true);
            if (definition.Has("worldCamera")) canvas.worldCamera = ResolveObjectReference(context, definition.Get("worldCamera")) as Camera;
            UIWJsonValue raycasterDefinition = definition.Get("raycaster");
            UGUI.GraphicRaycaster raycaster = target.GetComponent<UGUI.GraphicRaycaster>();
            if (raycasterDefinition.Get("enabled").Scalar == "true")
            {
                if (raycaster == null) raycaster = Undo.AddComponent<UGUI.GraphicRaycaster>(target);
                Undo.RecordObject(raycaster, "Set UIWeaver Graphic Raycaster");
                raycaster.enabled = true;
                if (raycasterDefinition.Has("ignoreReversedGraphics")) raycaster.ignoreReversedGraphics = raycasterDefinition.Get("ignoreReversedGraphics").Scalar == "true";
                if (raycasterDefinition.Has("blockingObjects"))
                    raycaster.blockingObjects = (UGUI.GraphicRaycaster.BlockingObjects)Enum.Parse(typeof(UGUI.GraphicRaycaster.BlockingObjects), ReadString(raycasterDefinition.Get("blockingObjects")), true);
            }
            else if (raycaster != null) { Undo.RecordObject(raycaster, "Set UIWeaver Graphic Raycaster"); raycaster.enabled = false; }
        }

        private static void SetIfPresent(UIWJsonValue obj, string key, Action<UIWJsonValue> setter)
        {
            if (obj.Has(key)) setter(obj.Get(key));
        }

        private static void AttachComponents(BuildContext context)
        {
            for (int i = 0; i < context.Objects.Items.Count; i++)
            {
                UIWJsonValue obj = context.Objects.Items[i];
                string objectId = ReadString(obj.Get("id"));
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue config = components.Items[c];
                    string id = ReadString(config.Get("id"));
                    if (!context.SelectedComponentIds.Contains(id)) continue;
                    Type type;
                    string error;
                    if (!UIWScriptBinder.TryResolveComponentType(ReadString(config.Get("type")), out type, out error)) throw new InvalidOperationException(error);
                    GameObject target = context.GameObjects[objectId];
                    int ordinal = GetTypeOrdinal(components, c, type);
                    Component[] attachedComponents = target.GetComponents(type);
                    Component attached = ordinal < attachedComponents.Length ? attachedComponents[ordinal] : null;
                    if (attached == null) attached = Undo.AddComponent(target, type);
                    Undo.RecordObject(attached, "Configure UIWeaver Component");
                    context.Components[id] = attached;
                }
            }
        }

        private static int GetTypeOrdinal(UIWJsonValue components, int currentIndex, Type type)
        {
            int ordinal = 0;
            for (int i = 0; i < currentIndex; i++)
            {
                Type previous;
                string ignored;
                if (UIWScriptBinder.TryResolveComponentType(ReadString(components.Items[i].Get("type")), out previous, out ignored) && previous == type)
                    ordinal++;
            }
            return ordinal;
        }

        private static void ApplyComponentProperties(BuildContext context)
        {
            for (int i = 0; i < context.Objects.Items.Count; i++)
            {
                UIWJsonValue obj = context.Objects.Items[i];
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue config = components.Items[c];
                    string id = ReadString(config.Get("id"));
                    Component target;
                    if (!context.Components.TryGetValue(id, out target)) continue;
                    SerializedObject serialized = new SerializedObject(target);
                    UIWJsonValue properties = config.Get("properties");
                    for (int p = 0; p < properties.Items.Count; p++)
                    {
                        UIWJsonValue property = properties.Items[p];
                        string path = ReadString(property.Get("path"));
                        SerializedProperty serializedProperty = serialized.FindProperty(path);
                        if (serializedProperty == null) throw new InvalidOperationException("Serialized property '" + path + "' was not found on " + target.GetType().FullName + ".");
                        SetJsonValue(context, serializedProperty, property.Get("value"));
                    }
                    serialized.ApplyModifiedProperties();
                    EditorUtility.SetDirty(target);
                }
            }
        }

        private static void ApplyEventBindings(BuildContext context)
        {
            UIWJsonValue events = context.Events;
            if (events == null) return;
            for (int i = 0; i < events.Items.Count; i++)
            {
                UIWJsonValue binding = events.Items[i];
                string id = ReadString(binding.Get("id"));
                if (!context.SelectedEventIds.Contains(id)) continue;
                string sourceId = ReadString(binding.Get("source").Get("componentId"));
                UIWJsonValue targetDefinition = binding.Get("target");
                string targetId = targetDefinition.Has("componentId") ? ReadString(targetDefinition.Get("componentId")) : null;
                Component source;
                Component target;
                if (!context.Components.TryGetValue(sourceId, out source))
                    throw new InvalidOperationException("An event source or target Component was not included in the selected build.");
                if (targetId != null)
                {
                    if (!context.Components.TryGetValue(targetId, out target)) throw new InvalidOperationException("An event target Component was not included in the selected build.");
                }
                else
                {
                    UnityEngine.Object assigned;
                    if (context.SceneReferenceAssignments == null || !context.SceneReferenceAssignments.TryGetValue(ReadString(targetDefinition.Get("sceneReference")), out assigned))
                        throw new InvalidOperationException("The Scene reference for this event target was not assigned.");
                    Type targetType;
                    string resolveError;
                    if (!UIWScriptBinder.TryResolveComponentType(ReadString(targetDefinition.Get("component")), out targetType, out resolveError))
                        throw new InvalidOperationException(resolveError);
                    target = assigned as Component;
                    if (target == null && assigned is GameObject) target = ((GameObject)assigned).GetComponent(targetType);
                    if (target == null || !targetType.IsInstanceOfType(target)) throw new InvalidOperationException("The assigned Scene reference does not contain Component '" + targetType.Name + "'.");
                }
                SerializedObject sourceObject = new SerializedObject(source);
                SerializedProperty eventProperty = sourceObject.FindProperty(ReadString(binding.Get("source").Get("eventPath")));
                SerializedProperty calls = eventProperty == null ? null : eventProperty.FindPropertyRelative("m_PersistentCalls.m_Calls");
                if (calls == null || !calls.isArray) throw new InvalidOperationException("The serialized UnityEvent listener list could not be found.");
                string methodName = ReadString(binding.Get("target").Get("method"));
                bool alreadyPresent = false;
                for (int c = 0; c < calls.arraySize; c++)
                {
                    SerializedProperty existingCall = calls.GetArrayElementAtIndex(c);
                    if (existingCall.FindPropertyRelative("m_Target").objectReferenceValue == target &&
                        existingCall.FindPropertyRelative("m_MethodName").stringValue == methodName) { alreadyPresent = true; break; }
                }
                if (alreadyPresent) continue;
                Undo.RecordObject(source, "Add UIWeaver UnityEvent Listener");
                int index = calls.arraySize;
                calls.InsertArrayElementAtIndex(index);
                SerializedProperty call = calls.GetArrayElementAtIndex(index);
                call.FindPropertyRelative("m_Target").objectReferenceValue = target;
                call.FindPropertyRelative("m_MethodName").stringValue = methodName;
                string mode = ReadString(binding.Get("mode"));
                int modeValue = mode == "dynamic" ? 0 : mode == "void" ? 1 : mode == "object" ? 2 : mode == "int" ? 3 : mode == "float" ? 4 : mode == "string" ? 5 : 6;
                call.FindPropertyRelative("m_Mode").intValue = modeValue;
                string callState = ReadString(binding.Get("callState"));
                call.FindPropertyRelative("m_CallState").intValue = callState == "off" ? 0 : callState == "editorAndRuntime" ? 1 : 2;
                SerializedProperty arguments = call.FindPropertyRelative("m_Arguments");
                arguments.FindPropertyRelative("m_ObjectArgument").objectReferenceValue = null;
                arguments.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName").stringValue = string.Empty;
                arguments.FindPropertyRelative("m_IntArgument").intValue = 0;
                arguments.FindPropertyRelative("m_FloatArgument").floatValue = 0f;
                arguments.FindPropertyRelative("m_StringArgument").stringValue = string.Empty;
                arguments.FindPropertyRelative("m_BoolArgument").boolValue = false;
                if (binding.Has("argument"))
                {
                    UIWJsonValue argument = binding.Get("argument");
                    if (mode == "int") arguments.FindPropertyRelative("m_IntArgument").intValue = (int)ReadDouble(argument);
                    else if (mode == "float") arguments.FindPropertyRelative("m_FloatArgument").floatValue = (float)ReadDouble(argument);
                    else if (mode == "string") arguments.FindPropertyRelative("m_StringArgument").stringValue = ReadString(argument);
                    else if (mode == "bool") arguments.FindPropertyRelative("m_BoolArgument").boolValue = argument.Scalar == "true";
                    else if (mode == "object")
                    {
                        UnityEngine.Object argumentObject = ResolveObjectReference(context, argument);
                        arguments.FindPropertyRelative("m_ObjectArgument").objectReferenceValue = argumentObject;
                        arguments.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName").stringValue = argumentObject == null ? string.Empty : argumentObject.GetType().AssemblyQualifiedName;
                    }
                }
                sourceObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(source);
            }
        }

        private static void SetJsonValue(BuildContext context, SerializedProperty property, UIWJsonValue value)
        {
            if (value == null || value.Kind == UIWJsonValue.ValueKind.Null)
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference) property.objectReferenceValue = null;
                else throw new InvalidOperationException("JSON null can only be assigned to a Unity object-reference property ('" + property.propertyPath + "').");
                return;
            }
            if (value.Kind == UIWJsonValue.ValueKind.Object && (value.Has("$asset") || value.Has("$builtinAsset") || value.Has("$object") || value.Has("$transform") || value.Has("$component") || value.Has("$sceneReference")))
            {
                UnityEngine.Object reference = ResolveObjectReference(context, value);
                if (property.propertyType == SerializedPropertyType.ExposedReference) property.exposedReferenceValue = reference;
                else if (property.propertyType == SerializedPropertyType.ObjectReference) property.objectReferenceValue = reference;
                else throw new InvalidOperationException("Object reference values can only be assigned to Unity object-reference properties ('" + property.propertyPath + "').");
                return;
            }
            if (value.Kind == UIWJsonValue.ValueKind.Object && value.Has("$enum"))
            {
                string enumName = ReadString(value.Get("$enum"));
                int enumIndex = Array.IndexOf(property.enumNames, enumName);
                if (enumIndex < 0) throw new InvalidOperationException("Enum value '" + enumName + "' is not valid for '" + property.propertyPath + "'.");
                property.enumValueIndex = enumIndex;
                return;
            }
            if (property.isArray && value.Kind == UIWJsonValue.ValueKind.Array)
            {
                property.arraySize = value.Items.Count;
                for (int i = 0; i < value.Items.Count; i++) SetJsonValue(context, property.GetArrayElementAtIndex(i), value.Items[i]);
                return;
            }
            if (property.propertyType == SerializedPropertyType.Generic && value.Kind == UIWJsonValue.ValueKind.Object)
            {
                for (int i = 0; i < value.Properties.Count; i++)
                {
                    SerializedProperty child = property.FindPropertyRelative(value.Properties[i].Name);
                    if (child == null) throw new InvalidOperationException("Serialized field '" + value.Properties[i].Name + "' was not found inside '" + property.propertyPath + "'.");
                    SetJsonValue(context, child, value.Properties[i].Value);
                }
                return;
            }
            double number;
            bool boolValue = value.Kind == UIWJsonValue.ValueKind.Boolean && value.Scalar == "true";
            switch (property.propertyType)
            {
                case SerializedPropertyType.String: property.stringValue = ReadString(value); return;
                case SerializedPropertyType.Boolean: property.boolValue = boolValue; return;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                    if (!value.TryGetNumber(out number) || number < int.MinValue || number > int.MaxValue) break;
                    property.intValue = (int)number; return;
                case SerializedPropertyType.Float:
                    if (!value.TryGetNumber(out number) || number < -float.MaxValue || number > float.MaxValue) break;
                    property.floatValue = (float)number; return;
                case SerializedPropertyType.Color: property.colorValue = ReadColor(value); return;
                case SerializedPropertyType.Vector2: property.vector2Value = ReadVector2(value); return;
                case SerializedPropertyType.Vector3: property.vector3Value = ReadVector3(value); return;
                case SerializedPropertyType.Vector4: property.vector4Value = ReadVector4(value); return;
                case SerializedPropertyType.Rect: property.rectValue = new Rect(ReadFloat(value.Get("x")), ReadFloat(value.Get("y")), ReadFloat(value.Get("width")), ReadFloat(value.Get("height"))); return;
                case SerializedPropertyType.Quaternion: property.quaternionValue = new Quaternion(ReadFloat(value.Get("x")), ReadFloat(value.Get("y")), ReadFloat(value.Get("z")), ReadFloat(value.Get("w"))); return;
                case SerializedPropertyType.ObjectReference: property.objectReferenceValue = null; return;
                case SerializedPropertyType.Enum:
                    int enumIdx = Array.IndexOf(property.enumNames, ReadString(value));
                    if (enumIdx >= 0) { property.enumValueIndex = enumIdx; return; }
                    break;
            }
            throw new InvalidOperationException("Value type at '" + property.propertyPath + "' is not compatible with the selected JSON value.");
        }

        private static UnityEngine.Object ResolveObjectReference(BuildContext context, UIWJsonValue value)
        {
            if (value.Has("$object"))
            {
                string id = ReadString(value.Get("$object").Get("objectId"));
                GameObject target;
                if (!context.GameObjects.TryGetValue(id, out target)) throw new InvalidOperationException("Object reference '" + id + "' is not present in the selected build.");
                return target;
            }
            if (value.Has("$transform"))
            {
                string id = ReadString(value.Get("$transform").Get("objectId"));
                GameObject target;
                if (!context.GameObjects.TryGetValue(id, out target)) throw new InvalidOperationException("Transform reference '" + id + "' is not present in the selected build.");
                return target.transform;
            }
            if (value.Has("$component"))
            {
                string id = ReadString(value.Get("$component").Get("componentId"));
                Component component;
                if (!context.Components.TryGetValue(id, out component)) throw new InvalidOperationException("Component reference '" + id + "' is not included in the selected build.");
                return component;
            }
            if (value.Has("$sceneReference"))
            {
                string id = ReadString(value.Get("$sceneReference"));
                UnityEngine.Object sceneObject;
                if (context.SceneReferenceAssignments != null && context.SceneReferenceAssignments.TryGetValue(id, out sceneObject)) return sceneObject;
                return null;
            }
            if (value.Has("$asset"))
            {
                UIWJsonValue reference = value.Get("$asset");
                string path = AssetDatabase.GUIDToAssetPath(ReadString(reference.Get("guid")));
                Type expected = ResolveUnityType(ReadString(reference.Get("type")));
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                string fileId = ReadString(reference.Get("fileId"));
                for (int i = 0; i < assets.Length; i++)
                {
                    if (assets[i] == null || expected != null && !expected.IsInstanceOfType(assets[i])) continue;
                    string guid; long localId;
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assets[i], out guid, out localId) && localId.ToString(CultureInfo.InvariantCulture) == fileId)
                        return assets[i];
                }
                throw new InvalidOperationException("Asset reference '" + fileId + "' at '" + path + "' could not be resolved.");
            }
            if (value.Has("$builtinAsset"))
            {
                UIWJsonValue reference = value.Get("$builtinAsset");
                Type expected = ResolveUnityType(ReadString(reference.Get("type")));
                UnityEngine.Object asset = expected == null ? null : Resources.Load(ReadString(reference.Get("resourcePath")), expected);
                if (asset == null) throw new InvalidOperationException("Built-in asset reference could not be loaded.");
                return asset;
            }
            return null;
        }

        internal static Type ResolveUnityType(string name)
        {
            Type type = Type.GetType(name, false);
            if (type != null) return type;
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(name, false);
                if (type != null) return type;
            }
            return null;
        }

        private static string ReadString(UIWJsonValue value) { return value != null && value.Kind == UIWJsonValue.ValueKind.String ? value.Scalar : string.Empty; }
        private static int ReadInt(UIWJsonValue value) { double number; return value != null && value.TryGetNumber(out number) ? (int)number : 0; }
        private static float ReadFloat(UIWJsonValue value) { double number; return value != null && value.TryGetNumber(out number) && number >= -float.MaxValue && number <= float.MaxValue ? (float)number : 0f; }
        private static double ReadDouble(UIWJsonValue value) { double number; return value != null && value.TryGetNumber(out number) ? number : 0d; }
        private static Vector2 ReadVector2(UIWJsonValue value) { return new Vector2(ReadFloat(value.Get("x")), ReadFloat(value.Get("y"))); }
        private static Vector3 ReadVector3(UIWJsonValue value) { return new Vector3(ReadFloat(value.Get("x")), ReadFloat(value.Get("y")), ReadFloat(value.Get("z"))); }
        private static Vector4 ReadVector4(UIWJsonValue value) { return new Vector4(ReadFloat(value.Get("x")), ReadFloat(value.Get("y")), ReadFloat(value.Get("z")), ReadFloat(value.Get("w"))); }
        private static Color ReadColor(UIWJsonValue value) { return new Color(ReadFloat(value.Get("r")), ReadFloat(value.Get("g")), ReadFloat(value.Get("b")), ReadFloat(value.Get("a"))); }
    }
}
