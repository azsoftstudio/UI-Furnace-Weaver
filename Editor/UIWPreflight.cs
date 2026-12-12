using System;
using System.Collections.Generic;
using System.Text;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Events;
using System.Reflection;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal enum UIWDiagnosticSeverity
    {
        Info,
        Warning,
        Error
    }

    internal sealed class UIWPreflightDiagnostic
    {
        public UIWDiagnosticSeverity Severity;
        public string Code;
        public string Location;
        public string Message;
    }

    internal sealed class UIWPlannedOperation
    {
        public string Id;
        public string Kind;
        public string TargetId;
        public string Summary;
        public string DisplayLabel;
        public string DisplaySummary;
        public string ConfiguredOptions;
        public string SelectionGroupKey;
        public string SelectionGroupLabel;
        public string DependencyReason;
        public readonly List<string> RequiredByComponentNames = new List<string>();
        public readonly List<string> RequiredByOperationIds = new List<string>();
        public readonly List<string> DependsOn = new List<string>();
        public readonly Dictionary<string, string> DependencyReasons = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    internal sealed class UIWRequiredComponentInfo
    {
        public Type ComponentType;
        public readonly List<Type> RequiredBy = new List<Type>();
    }

    internal sealed class UIWPreflightResult
    {
        public UIWDocument Document;
        public readonly List<UIWPreflightDiagnostic> Diagnostics = new List<UIWPreflightDiagnostic>();
        public readonly List<UIWPlannedOperation> Operations = new List<UIWPlannedOperation>();
        public readonly Dictionary<string, UIWPlannedOperation> OperationById = new Dictionary<string, UIWPlannedOperation>(StringComparer.Ordinal);

        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                    if (Diagnostics[i].Severity == UIWDiagnosticSeverity.Error) return true;
                return false;
            }
        }

    }

    internal static class UIWPreflight
    {
        public static UIWPreflightResult Analyze(TextAsset source, Scene targetScene)
        {
            return Analyze(source, targetScene, null);
        }

        public static UIWPreflightResult Analyze(TextAsset source, Scene targetScene, Dictionary<string, UnityEngine.Object> sceneReferenceAssignments)
        {
            var result = new UIWPreflightResult();
            if (source == null)
            {
                Add(result, UIWDiagnosticSeverity.Error, "UIW1001", "document", "Select a JSON TextAsset before running preflight.");
                return result;
            }

            UIWDocument document;
            string error;
            if (!UIWDocument.TryParse(source.text, out document, out error))
            {
                Add(result, UIWDiagnosticSeverity.Error, "UIW1002", "document", error);
                return result;
            }
            result.Document = document;

            if (document.schemaVersion == 4)
            {
                AnalyzeSchema4(document, targetScene, sceneReferenceAssignments, result);
                return result;
            }

            var existingById = FindSceneIdentities(targetScene, result);
            if (!UIWScriptBinder.TryPrepare(document, out _, out error))
                Add(result, UIWDiagnosticSeverity.Error, "UIW2001", "components", error);

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                if (element.type != "Image") continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(element.spritePath);
                if (sprite == null)
                    Add(result, UIWDiagnosticSeverity.Error, "UIW3001", "elements[" + i + "].spritePath",
                        "Sprite asset '" + element.spritePath + "' could not be loaded as a Sprite. Check the path and the asset's Texture Type/import settings.");
            }

            ValidateCurrentBuilderConstraints(document, existingById, targetScene, result);
            if (result.HasErrors) return result;

            AddCanvasOperation(document, existingById, result);
            List<string> eventSystemDependencies = AddEventSystemOperations(targetScene, document, result);
            AddElementOperations(document, existingById, eventSystemDependencies, result);
            ReportUnmatchedIdentities(document, existingById, result);
            DecorateOperations(document, result);
            return result;
        }

        private static void AnalyzeSchema4(UIWDocument document, Scene targetScene, Dictionary<string, UnityEngine.Object> sceneReferenceAssignments, UIWPreflightResult result)
        {
            if (document.schema4 == null || document.schema4.Root == null)
            {
                Add(result, UIWDiagnosticSeverity.Error, "UIW1003", "document/schemaVersion", "Schema 4 data is unavailable. Reimport or reselect the document.");
                return;
            }
            Dictionary<string, GameObject> existing = FindSceneIdentities(targetScene, result);
            UIWJsonValue objects = document.schema4.Root.Get("objects");
            ValidateSchema4SceneReferences(document.schema4.Root, targetScene, sceneReferenceAssignments, result);
            var objectsById = new Dictionary<string, UIWJsonValue>(objects.Items.Count, StringComparer.Ordinal);
            for (int i = 0; i < objects.Items.Count; i++)
                objectsById[ReadJsonString(objects.Items[i].Get("id"))] = objects.Items[i];
            var componentTypes = new Dictionary<string, Type>(StringComparer.Ordinal);
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue obj = objects.Items[i];
                string id = obj.Get("id").Scalar;
                string name = obj.Get("name").Scalar;
                bool isCanvas = obj.Has("canvas");
                GameObject current;
                bool found = existing.TryGetValue(id, out current);
                string operationId = (isCanvas && id == document.canvas.id ? "canvas:" : "element:") + id;
                string parentId = obj.Get("parentId").Kind == UIWJsonValue.ValueKind.Null ? null : obj.Get("parentId").Scalar;
                string summary = (found ? "Update" : "Add") + " GameObject '" + name + "'" +
                    (isCanvas ? " with Canvas settings" : " with its RectTransform") +
                    (parentId == null ? ", as a Scene root." : ", under '" + GetSchema4ObjectName(objectsById, parentId) + "'.");
                AddOperation(result, found ? "Update" : "Add", operationId, id, summary);
                UIWPlannedOperation op = result.Operations[result.Operations.Count - 1];
                if (!string.IsNullOrWhiteSpace(ReadJsonString(obj.Get("buildGroup"))))
                {
                    string group = ReadJsonString(obj.Get("buildGroup")).Trim();
                    op.SelectionGroupKey = "@uiw:author:" + group.ToUpperInvariant();
                    op.SelectionGroupLabel = group;
                }
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue component = components.Items[c];
                    string componentId = component.Get("id").Scalar;
                    string typeName = component.Get("type").Scalar;
                    string location = "objects[" + i + "].components[" + c + "]";
                    Type type;
                    string resolveError;
                    if (!UIWScriptBinder.TryResolveComponentType(typeName, out type, out resolveError) ||
                        !typeof(Component).IsAssignableFrom(type) || type == typeof(Transform) || type == typeof(RectTransform) ||
                        type.IsAbstract || type.ContainsGenericParameters || UIWScriptBinder.IsEditorOnlyAssembly(type.Assembly))
                    {
                        Add(result, UIWDiagnosticSeverity.Error, "UIW2001", location + ".type",
                            "Component '" + typeName + "' cannot be resolved as a concrete runtime Component. " + (resolveError ?? string.Empty));
                        continue;
                    }
                    string declaredAssembly = ReadJsonString(component.Get("assembly"));
                    if (!string.IsNullOrEmpty(declaredAssembly) && !string.Equals(declaredAssembly, type.Assembly.GetName().Name, StringComparison.Ordinal))
                    {
                        Add(result, UIWDiagnosticSeverity.Error, "UIW2002", location + ".assembly", "Component '" + typeName + "' resolved from assembly '" + type.Assembly.GetName().Name + "', but the document declares '" + declaredAssembly + "'.");
                        continue;
                    }
                    componentTypes[componentId] = type;
                    int propertyCount = component.Get("properties").Items.Count;
                    string componentOpId = "v4-component:" + componentId;
                    bool componentExists = found && current.GetComponent(type) != null;
                    AddOperation(result, componentExists ? "Update component" : "Add component", componentOpId, id,
                        (componentExists ? "Configure " : "Attach ") + type.Name + " on '" + name + "' (" + propertyCount + " configured properties).");
                    UIWPlannedOperation componentOp = result.Operations[result.Operations.Count - 1];
                    componentOp.SelectionGroupKey = op.SelectionGroupKey;
                    componentOp.SelectionGroupLabel = op.SelectionGroupLabel;
                    componentOp.ConfiguredOptions = propertyCount + " properties";
                    AddDependency(componentOp, operationId, "The GameObject must exist before its Component can be attached and configured.");
                    for (int p = 0; p < component.Get("properties").Items.Count; p++)
                    {
                        string path = ReadJsonString(component.Get("properties").Items[p].Get("path"));
                        Type fieldType;
                        if (!UIWScriptBinder.TryGetSerializedFieldCached(type, path, out fieldType, out resolveError))
                            Add(result, UIWDiagnosticSeverity.Error, "UIW2101", location + ".properties[" + p + "]", resolveError);
                    }
                }
            }
            AddSchema4RequiredComponentOperations(objects, existing, componentTypes, result);
            // Parent references may point forward in the JSON array; resolve dependencies after indexing all objects.
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue obj = objects.Items[i];
                UIWJsonValue parentValue = obj.Get("parentId");
                if (parentValue.Kind == UIWJsonValue.ValueKind.Null) continue;
                string parentId = parentValue.Scalar;
                string childId = ReadJsonString(obj.Get("id"));
                UIWPlannedOperation childOperation = FindObjectOperation(result, childId);
                UIWPlannedOperation parentOperation = FindObjectOperation(result, parentId);
                if (childOperation == null || parentOperation == null)
                    Add(result, UIWDiagnosticSeverity.Error, "UIW4101", "objects[" + i + "].parentId", "The parent operation could not be resolved.");
                else AddDependency(childOperation, parentOperation.Id, "The parent GameObject must be present before this object can be placed beneath it.");
            }
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue obj = objects.Items[i];
                string objectId = ReadJsonString(obj.Get("id"));
                string objectOperationId = FindObjectOperation(result, objectId)?.Id;
                UIWJsonValue canvas = obj.Get("canvas");
                if (canvas != null && canvas.Has("worldCamera"))
                {
                    AddSchema4ReferenceDependencies(result, canvas.Get("worldCamera"), objectOperationId, objects, "Canvas camera");
                    string assetError;
                    if (!ContainsSchema4SceneReference(canvas.Get("worldCamera")) && !UIWBuildExecutorV4.ValidateAssetReferences(canvas.Get("worldCamera"), out assetError))
                        Add(result, UIWDiagnosticSeverity.Error, "UIW3002", "objects[" + i + "].canvas.worldCamera", assetError);
                }
                if (canvas != null && canvas.Has("sorting"))
                {
                    UIWJsonValue sorting = canvas.Get("sorting");
                    if (sorting.Has("layerName"))
                    {
                        string layerName = ReadJsonString(sorting.Get("layerName"));
                        bool foundLayer = false;
                        SortingLayer[] layers = SortingLayer.layers;
                        for (int layer = 0; layer < layers.Length; layer++)
                            if (string.Equals(layers[layer].name, layerName, StringComparison.Ordinal)) { foundLayer = true; break; }
                        if (!foundLayer) Add(result, UIWDiagnosticSeverity.Error, "UIW4202", "objects[" + i + "].canvas.sorting.layerName", "Sorting Layer '" + layerName + "' does not exist in this Unity project.");
                    }
                }
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue component = components.Items[c];
                    string componentId = ReadJsonString(component.Get("id"));
                    UIWPlannedOperation componentOperation = FindOperation(result, "v4-component:" + componentId);
                    if (componentOperation == null) continue;
                    UIWJsonValue properties = component.Get("properties");
                    for (int p = 0; p < properties.Items.Count; p++)
                    {
                        UIWJsonValue value = properties.Items[p].Get("value");
                        AddSchema4ReferenceDependencies(result, value, componentOperation.Id, objects, "Serialized property");
                        string assetError;
                        if (!UIWBuildExecutorV4.ValidateAssetReferences(value, out assetError))
                            Add(result, UIWDiagnosticSeverity.Error, "UIW3002", "objects[" + i + "].components[" + c + "].properties[" + p + "]", assetError);
                    }
                }
            }
            AnalyzeSchema4Events(document, objects, objectsById, componentTypes, sceneReferenceAssignments, result);
            if (result.HasErrors) return;

            DecorateOperations(document, result);
            for (int i = 0; i < result.Operations.Count; i++)
            {
                UIWPlannedOperation op = result.Operations[i];
                if (!op.Id.StartsWith("v4-component:", StringComparison.Ordinal)) continue;
                string componentId = op.Id.Substring("v4-component:".Length);
                Type type;
                if (componentTypes.TryGetValue(componentId, out type))
                {
                    GameObject target;
                    string targetName = existing.TryGetValue(op.TargetId, out target) ? target.name : GetSchema4ObjectName(objectsById, op.TargetId);
                    op.DisplayLabel = op.Kind + ": " + type.Name + " on " + targetName;
                    op.DisplaySummary = op.Summary;
                }
            }
        }

        private static void AddSchema4RequiredComponentOperations(UIWJsonValue objects,
            Dictionary<string, GameObject> existing, Dictionary<string, Type> componentTypes, UIWPreflightResult result)
        {
            var requirementsById = new Dictionary<string, UIWPlannedOperation>(StringComparer.Ordinal);
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue obj = objects.Items[i];
                string objectId = ReadJsonString(obj.Get("id"));
                GameObject current;
                existing.TryGetValue(objectId, out current);
                var available = new HashSet<Type> { typeof(RectTransform) };
                if (current != null)
                {
                    Component[] attached = current.GetComponents<Component>();
                    for (int c = 0; c < attached.Length; c++) if (attached[c] != null) available.Add(attached[c].GetType());
                }
                UIWJsonValue components = obj.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    Type configuredType;
                    if (componentTypes.TryGetValue(ReadJsonString(components.Items[c].Get("id")), out configuredType)) available.Add(configuredType);
                }
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue component = components.Items[c];
                    string componentId = ReadJsonString(component.Get("id"));
                    Type rootType;
                    if (!componentTypes.TryGetValue(componentId, out rootType)) continue;
                    UIWPlannedOperation ownerOperation = FindOperation(result, "v4-component:" + componentId);
                    if (ownerOperation == null) continue;
                    var visited = new HashSet<Type>();
                    var pending = new Queue<Type>();
                    pending.Enqueue(rootType);
                    while (pending.Count > 0)
                    {
                        Type requiredByType = pending.Dequeue();
                        if (requiredByType == null || !visited.Add(requiredByType)) continue;
                        List<Type> requiredTypes;
                        string error;
                        if (!UIWScriptBinder.TryGetRequiredComponentTypes(requiredByType.AssemblyQualifiedName, out requiredTypes, out error)) continue;
                        for (int r = 0; r < requiredTypes.Count; r++)
                        {
                            Type requiredType = requiredTypes[r];
                            bool satisfied = false;
                            foreach (Type availableType in available)
                                if (requiredType.IsAssignableFrom(availableType)) { satisfied = true; break; }
                            if (satisfied) continue;
                            available.Add(requiredType);
                            pending.Enqueue(requiredType);
                            string dependencyId = "requirecomponent:" + objectId + ":" + requiredType.FullName;
                            UIWPlannedOperation dependency;
                            if (!requirementsById.TryGetValue(dependencyId, out dependency))
                            {
                                AddOperation(result, "Unity dependency", dependencyId, objectId,
                                    "Unity adds required Component '" + requiredType.FullName + "' when the selected Component is attached.");
                                dependency = result.Operations[result.Operations.Count - 1];
                                requirementsById.Add(dependencyId, dependency);
                            }
                            if (!dependency.RequiredByComponentNames.Contains(rootType.Name)) dependency.RequiredByComponentNames.Add(rootType.Name);
                            if (!dependency.RequiredByOperationIds.Contains(ownerOperation.Id)) dependency.RequiredByOperationIds.Add(ownerOperation.Id);
                            AddDependency(ownerOperation, dependencyId, "Unity requires " + requiredType.Name + " on the same GameObject for " + rootType.Name + " to work.");
                        }
                    }
                }
            }
        }

        private static void ValidateSchema4SceneReferences(UIWJsonValue root, Scene targetScene,
            Dictionary<string, UnityEngine.Object> assignments, UIWPreflightResult result)
        {
            UIWJsonValue references = root.Get("sceneReferences");
            if (references == null) return;
            for (int i = 0; i < references.Items.Count; i++)
            {
                UIWJsonValue reference = references.Items[i];
                string id = ReadJsonString(reference.Get("id"));
                string typeName = ReadJsonString(reference.Get("expectedType"));
                Type expectedType = string.IsNullOrWhiteSpace(typeName) ? typeof(UnityEngine.Object) : UIWBuildExecutorV4.ResolveUnityType(typeName);
                if (expectedType == null)
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW4203", "sceneReferences[" + i + "].expectedType", "Scene reference type '" + typeName + "' is not available in this project.");
                    continue;
                }
                bool required = !reference.Has("required") || reference.Get("required").Scalar == "true";
                UnityEngine.Object assigned;
                if (assignments == null || !assignments.TryGetValue(id, out assigned) || assigned == null)
                {
                    if (required) Add(result, UIWDiagnosticSeverity.Error, "UIW4204", "sceneReferences[" + i + "]", "Assign a Scene object for '" + ReadJsonString(reference.Get("description")) + "' in the Scene References section.");
                    continue;
                }
                if (!expectedType.IsInstanceOfType(assigned))
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW4205", "sceneReferences[" + i + "]", "The assigned object is not a " + expectedType.Name + ".");
                    continue;
                }
                if (assigned is Component component && component.gameObject.scene != targetScene || assigned is GameObject gameObject && gameObject.scene != targetScene)
                    Add(result, UIWDiagnosticSeverity.Error, "UIW4206", "sceneReferences[" + i + "]", "The assigned object must belong to the target Scene.");
            }
        }

        private static void AnalyzeSchema4Events(UIWDocument document, UIWJsonValue objects, Dictionary<string, UIWJsonValue> objectsById,
            Dictionary<string, Type> componentTypes, Dictionary<string, UnityEngine.Object> sceneReferenceAssignments, UIWPreflightResult result)
        {
            UIWJsonValue events = document.schema4.Root.Get("events");
            if (events == null) return;
            for (int i = 0; i < events.Items.Count; i++)
            {
                UIWJsonValue binding = events.Items[i];
                string location = "events[" + i + "]";
                UIWJsonValue target = binding.Get("target");
                string sourceObjectId = ReadJsonString(binding.Get("source").Get("objectId"));
                string sourceComponentId = ReadJsonString(binding.Get("source").Get("componentId"));
                string targetObjectId = target.Has("objectId") ? ReadJsonString(target.Get("objectId")) : null;
                string targetComponentId = target.Has("componentId") ? ReadJsonString(target.Get("componentId")) : null;
                string eventPath = ReadJsonString(binding.Get("source").Get("eventPath"));
                string methodName = ReadJsonString(target.Get("method"));
                string mode = ReadJsonString(binding.Get("mode"));
                Type sourceType, targetType;
                if (!componentTypes.TryGetValue(sourceComponentId, out sourceType))
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW6002", location, "The event source Component type is unavailable in this project.");
                    continue;
                }
                if (targetComponentId != null)
                {
                    if (!componentTypes.TryGetValue(targetComponentId, out targetType))
                    {
                        Add(result, UIWDiagnosticSeverity.Error, "UIW6002", location, "The event target Component type is unavailable in this project.");
                        continue;
                    }
                }
                else
                {
                    string componentName = ReadJsonString(target.Get("component"));
                    string resolveError;
                    if (!UIWScriptBinder.TryResolveComponentType(componentName, out targetType, out resolveError))
                    {
                        Add(result, UIWDiagnosticSeverity.Error, "UIW6002", location + ".target.component", resolveError);
                        continue;
                    }
                    string sceneRefId = ReadJsonString(target.Get("sceneReference"));
                    UnityEngine.Object assigned;
                    if (sceneReferenceAssignments == null || !sceneReferenceAssignments.TryGetValue(sceneRefId, out assigned) || assigned == null)
                    {
                        Add(result, UIWDiagnosticSeverity.Error, "UIW4204", location + ".target.sceneReference", "Assign the Scene object required by this event target.");
                        continue;
                    }
                    Component assignedTargetComponent = assigned as Component;
                    if (assignedTargetComponent == null && assigned is GameObject) assignedTargetComponent = ((GameObject)assigned).GetComponent(targetType);
                    if (assignedTargetComponent == null || !targetType.IsInstanceOfType(assignedTargetComponent))
                    {
                        Add(result, UIWDiagnosticSeverity.Error, "UIW6002", location + ".target.component", "The assigned Scene object does not contain Component '" + targetType.Name + "'.");
                        continue;
                    }
                }
                Type eventType;
                string fieldError;
                if (!UIWScriptBinder.TryGetSerializedFieldCached(sourceType, eventPath, out eventType, out fieldError) || !typeof(UnityEventBase).IsAssignableFrom(eventType))
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW6003", location + ".source.eventPath", "'" + eventPath + "' is not a serialized UnityEvent field on " + sourceType.Name + ". " + fieldError);
                    continue;
                }
                MethodInfo method = FindCompatibleEventMethod(targetType, methodName, mode, eventType);
                if (method == null)
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW6004", location + ".target.method", "No public instance method '" + methodName + "' on " + targetType.Name + " matches the '" + mode + "' event call mode.");
                    continue;
                }
                if (ContainsSchema4SceneReference(binding.Get("argument")))
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW6005", location + ".argument", "Scene-object event arguments need a Scene-reference assignment UI, which is not available yet.");
                    continue;
                }
                if (!ValidateSchema4EventArgument(binding, method, componentTypes, sceneReferenceAssignments))
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW6006", location + ".argument", "The event argument does not match the selected call mode or target method parameter type.");
                    continue;
                }
                UIWPlannedOperation eventOperation = new UIWPlannedOperation
                {
                    Id = "v4-event:" + ReadJsonString(binding.Get("id")),
                    Kind = "Bind event",
                    TargetId = sourceObjectId,
                    Summary = "Bind " + eventPath + " to " + targetType.Name + "." + method.Name + " (" + mode + ").",
                    DisplayLabel = "Bind " + ShortTypeName(eventPath) + " to " + targetType.Name + "." + method.Name,
                    DisplaySummary = "Adds a persistent UnityEvent listener and preserves other listeners."
                };
                RegisterOperation(result, eventOperation);
                UIWPlannedOperation sourceComponent = FindOperation(result, "v4-component:" + sourceComponentId);
                UIWPlannedOperation targetComponent = targetComponentId == null ? null : FindOperation(result, "v4-component:" + targetComponentId);
                if (sourceComponent != null) AddDependency(eventOperation, sourceComponent.Id, "The event source Component must exist before its listener can be configured.");
                if (targetComponent != null) AddDependency(eventOperation, targetComponent.Id, "The listener target Component must exist before it can be assigned.");
                UIWPlannedOperation sourceObject = FindObjectOperation(result, sourceObjectId);
                UIWPlannedOperation targetObject = string.IsNullOrEmpty(targetObjectId) ? null : FindObjectOperation(result, targetObjectId);
                if (sourceObject != null) AddDependency(eventOperation, sourceObject.Id, "The source GameObject must exist before its event can be configured.");
                if (targetObject != null) AddDependency(eventOperation, targetObject.Id, "The target GameObject must exist before its event can be configured.");
                UIWJsonValue sourceObjectEntry;
                objectsById.TryGetValue(sourceObjectId, out sourceObjectEntry);
                string group = sourceObjectEntry == null ? string.Empty : ReadJsonString(sourceObjectEntry.Get("buildGroup"));
                if (!string.IsNullOrWhiteSpace(group))
                {
                    eventOperation.SelectionGroupKey = "@uiw:author:" + group.Trim().ToUpperInvariant();
                    eventOperation.SelectionGroupLabel = group.Trim();
                }
                AddSchema4ReferenceDependencies(result, binding.Get("argument"), eventOperation.Id, objects, "UnityEvent argument");
                string assetError;
                if (!UIWBuildExecutorV4.ValidateAssetReferences(binding.Get("argument"), out assetError))
                    Add(result, UIWDiagnosticSeverity.Error, "UIW3002", location + ".argument", assetError);
            }
        }

        private static bool ValidateSchema4EventArgument(UIWJsonValue binding, MethodInfo method,
            Dictionary<string, Type> componentTypes, Dictionary<string, UnityEngine.Object> sceneReferenceAssignments)
        {
            string mode = ReadJsonString(binding.Get("mode"));
            if (mode == "dynamic" || mode == "void") return !binding.Has("argument");
            if (!binding.Has("argument")) return false;
            UIWJsonValue argument = binding.Get("argument");
            Type parameter = method.GetParameters()[0].ParameterType;
            double number;
            switch (mode)
            {
                case "int": return parameter == typeof(int) && argument.TryGetNumber(out number) && Math.Floor(number) == number && number >= int.MinValue && number <= int.MaxValue;
                case "float": return (parameter == typeof(float) || parameter == typeof(double)) && argument.TryGetNumber(out number) && !double.IsNaN(number) && !double.IsInfinity(number);
                case "string": return parameter == typeof(string) && argument.Kind == UIWJsonValue.ValueKind.String;
                case "bool": return parameter == typeof(bool) && argument.Kind == UIWJsonValue.ValueKind.Boolean;
                case "object":
                    if (!typeof(UnityEngine.Object).IsAssignableFrom(parameter) || argument.Kind != UIWJsonValue.ValueKind.Object) return false;
                    Type argumentType = null;
                    if (argument.Has("$object")) argumentType = typeof(GameObject);
                    else if (argument.Has("$transform")) argumentType = typeof(RectTransform);
                    else if (argument.Has("$component")) componentTypes.TryGetValue(ReadJsonString(argument.Get("$component").Get("componentId")), out argumentType);
                    else if (argument.Has("$asset")) argumentType = UIWBuildExecutorV4.ResolveUnityType(ReadJsonString(argument.Get("$asset").Get("type")));
                    else if (argument.Has("$builtinAsset")) argumentType = UIWBuildExecutorV4.ResolveUnityType(ReadJsonString(argument.Get("$builtinAsset").Get("type")));
                    else if (argument.Has("$sceneReference"))
                    {
                        UnityEngine.Object assigned;
                        if (sceneReferenceAssignments != null && sceneReferenceAssignments.TryGetValue(ReadJsonString(argument.Get("$sceneReference")), out assigned) && assigned != null)
                            argumentType = assigned.GetType();
                    }
                    return argumentType != null && parameter.IsAssignableFrom(argumentType);
                default: return false;
            }
        }

        private static MethodInfo FindCompatibleEventMethod(Type targetType, string methodName, string mode, Type eventType)
        {
            Type[] parameters = EventParameterTypes(eventType);
            int expectedCount = mode == "dynamic" ? parameters.Length : (mode == "void" ? 0 : 1);
            MethodInfo[] methods = targetType.GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (method.IsGenericMethod || method.Name != methodName) continue;
                ParameterInfo[] methodParameters = method.GetParameters();
                if (methodParameters.Length != expectedCount) continue;
                if (mode == "dynamic")
                {
                    bool matches = true;
                    for (int p = 0; p < methodParameters.Length; p++)
                        if (!methodParameters[p].ParameterType.IsAssignableFrom(parameters[p])) { matches = false; break; }
                    if (!matches) continue;
                }
                else if (expectedCount == 1)
                {
                    Type parameter = methodParameters[0].ParameterType;
                    if (mode == "int" && parameter != typeof(int) || mode == "float" && parameter != typeof(float) && parameter != typeof(double) ||
                        mode == "string" && parameter != typeof(string) || mode == "bool" && parameter != typeof(bool) ||
                        mode == "object" && !typeof(UnityEngine.Object).IsAssignableFrom(parameter)) continue;
                }
                return method;
            }
            return null;
        }

        private static Type[] EventParameterTypes(Type eventType)
        {
            for (Type current = eventType; current != null; current = current.BaseType)
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(UnityEvent<>))
                    return current.GetGenericArguments();
            return Type.EmptyTypes;
        }

        private static UIWPlannedOperation FindObjectOperation(UIWPreflightResult result, string objectId)
        {
            UIWPlannedOperation operation;
            return result.OperationById.TryGetValue("canvas:" + objectId, out operation) ||
                result.OperationById.TryGetValue("element:" + objectId, out operation) ? operation : null;
        }

        private static UIWPlannedOperation FindOperation(UIWPreflightResult result, string operationId)
        {
            UIWPlannedOperation operation;
            return result.OperationById.TryGetValue(operationId, out operation) ? operation : null;
        }

        private static bool ContainsSchema4SceneReference(UIWJsonValue value)
        {
            if (value == null) return false;
            if (value.Kind == UIWJsonValue.ValueKind.Object)
            {
                if (value.Has("$sceneReference")) return true;
                for (int i = 0; i < value.Properties.Count; i++) if (ContainsSchema4SceneReference(value.Properties[i].Value)) return true;
            }
            else if (value.Kind == UIWJsonValue.ValueKind.Array)
                for (int i = 0; i < value.Items.Count; i++) if (ContainsSchema4SceneReference(value.Items[i])) return true;
            return false;
        }

        private static void AddSchema4ReferenceDependencies(UIWPreflightResult result, UIWJsonValue value,
            string requiringOperationId, UIWJsonValue objects, string context)
        {
            if (value == null || string.IsNullOrEmpty(requiringOperationId)) return;
            if (value.Kind == UIWJsonValue.ValueKind.Object)
            {
                UIWJsonValue objectRef = value.Get("$object");
                if (objectRef != null)
                {
                    string targetId = ReadJsonString(objectRef.Get("objectId"));
                    UIWPlannedOperation target = FindObjectOperation(result, targetId);
                    if (target != null) AddDependency(FindOperation(result, requiringOperationId), target.Id,
                        context + " references this GameObject, so it must exist before the reference can be assigned.");
                }
                UIWJsonValue transformRef = value.Get("$transform");
                if (transformRef != null)
                {
                    string targetId = ReadJsonString(transformRef.Get("objectId"));
                    UIWPlannedOperation target = FindObjectOperation(result, targetId);
                    if (target != null) AddDependency(FindOperation(result, requiringOperationId), target.Id,
                        context + " references this object's RectTransform, so the GameObject must exist before the reference can be assigned.");
                }
                UIWJsonValue componentRef = value.Get("$component");
                if (componentRef != null)
                {
                    string targetId = ReadJsonString(componentRef.Get("componentId"));
                    UIWPlannedOperation target = FindOperation(result, "v4-component:" + targetId);
                    if (target != null) AddDependency(FindOperation(result, requiringOperationId), target.Id,
                        context + " references this Component, so it must be attached before the reference can be assigned.");
                }
                for (int i = 0; i < value.Properties.Count; i++)
                    AddSchema4ReferenceDependencies(result, value.Properties[i].Value, requiringOperationId, objects, context);
            }
            else if (value.Kind == UIWJsonValue.ValueKind.Array)
                for (int i = 0; i < value.Items.Count; i++) AddSchema4ReferenceDependencies(result, value.Items[i], requiringOperationId, objects, context);
        }

        private static string ReadJsonString(UIWJsonValue value)
        {
            string text;
            return value != null && value.TryGetString(out text) ? text : string.Empty;
        }

        private static string GetSchema4ObjectName(Dictionary<string, UIWJsonValue> objects, string id)
        {
            UIWJsonValue item;
            return objects.TryGetValue(id, out item) ? ReadJsonString(item.Get("name")) : id;
        }

        private static Dictionary<string, GameObject> FindSceneIdentities(Scene targetScene, UIWPreflightResult result)
        {
            var objects = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            List<UIWElementIdentity> identities = FindSceneComponents<UIWElementIdentity>(targetScene);
            identities.Sort(CompareIdentityLocation);
            for (int i = 0; i < identities.Count; i++)
            {
                UIWElementIdentity identity = identities[i];
                if (identity == null) continue;
                if (string.IsNullOrWhiteSpace(identity.Id))
                {
                    Add(result, UIWDiagnosticSeverity.Warning, "UIW4001", "scene/" + identity.gameObject.name,
                        "This UIWeaver identity marker has no ID and cannot be matched to a document object.");
                    continue;
                }
                GameObject previous;
                if (objects.TryGetValue(identity.Id, out previous))
                {
                    Add(result, UIWDiagnosticSeverity.Error, "UIW4002", "scene/id=" + identity.Id,
                        "The active scene has duplicate UIWeaver IDs on '" + previous.name + "' and '" + identity.gameObject.name + "'. Resolve the duplicate before updating this document.");
                    continue;
                }
                objects.Add(identity.Id, identity.gameObject);
            }
            return objects;
        }

        private static void ValidateCurrentBuilderConstraints(UIWDocument document, Dictionary<string, GameObject> existing, Scene targetScene, UIWPreflightResult result)
        {
            var documentIds = new HashSet<string>(StringComparer.Ordinal) { document.canvas.id };
            for (int i = 0; i < document.elements.Count; i++) documentIds.Add(document.elements[i].id);

            if (existing.ContainsKey(document.canvas.id) && existing[document.canvas.id].GetComponent<Canvas>() == null)
                Add(result, UIWDiagnosticSeverity.Warning, "UIW4003", "canvas/" + document.canvas.id,
                    "The matching scene object has no Canvas. Build will add one to that object.");

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                GameObject existingObject;
                if (existing.TryGetValue(element.id, out existingObject) && existingObject.GetComponent<RectTransform>() == null)
                    Add(result, UIWDiagnosticSeverity.Warning, "UIW4004", "elements[" + i + "]",
                        "The matching scene object has no RectTransform. The build will attempt to add one through Unity's required-component behavior.");

                if (!string.IsNullOrEmpty(element.parentId) && element.parentId != document.canvas.id && !existing.ContainsKey(element.parentId))
                {
                    int parentIndex = IndexOfElement(document, element.parentId);
                    if (parentIndex > i)
                        Add(result, UIWDiagnosticSeverity.Error, "UIW4005", "elements[" + i + "].parentId",
                            "The parent is a new element later in the JSON array. This prototype builder needs new parents before their children; move the parent earlier in the document.");
                }
            }

        }

        private static void AddCanvasOperation(UIWDocument document, Dictionary<string, GameObject> existing, UIWPreflightResult result)
        {
            GameObject current;
            bool found = existing.TryGetValue(document.canvas.id, out current);
            string before = found ? DescribeCanvas(current) : "(not present)";
            string after = "Canvas '" + (found ? current.name : "UIW_Canvas") + "': Screen Space Overlay; " +
                document.canvas.referenceWidth + "×" + document.canvas.referenceHeight + " Scale With Screen Size; GraphicRaycaster enabled; EventSystem/input setup checked separately.";
            AddOperation(result, found ? "Update" : "Add", "canvas:" + document.canvas.id, document.canvas.id,
                before + " -> " + after);
        }

        private static List<string> AddEventSystemOperations(Scene targetScene, UIWDocument document, UIWPreflightResult result)
        {
            List<EventSystem> systems = FindSceneComponents<EventSystem>(targetScene);
            if (systems.Count == 0)
                Add(result, UIWDiagnosticSeverity.Info, "UIW5002", "scene/EventSystem",
                    "No EventSystem was found in the target scene. UIWeaver will not choose or add an input backend. Add the EventSystem and input module appropriate for your project if generated controls need interaction.");
            return new List<string>();
        }
        private static void AddElementOperations(UIWDocument document, Dictionary<string, GameObject> existing,
            List<string> eventSystemDependencies, UIWPreflightResult result)
        {
            var canvasDependency = "canvas:" + document.canvas.id;
            var requiredOperationsById = new Dictionary<string, UIWPlannedOperation>(StringComparer.Ordinal);
            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                GameObject current;
                bool found = existing.TryGetValue(element.id, out current);
                string id = "element:" + element.id;
                string before = found ? DescribeElement(current) : "(not present)";
                string after = "'" + ElementName(element) + "' (" + element.type + "), parent=" +
                    (string.IsNullOrEmpty(element.parentId) ? document.canvas.id : element.parentId) + ", centered anchors, position=(" +
                    element.positionX.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                    element.positionY.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "), size=(" +
                    element.width.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                    element.height.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ")";
                if (element.type == "Text") after += ", text='" + Limit(element.text) + "', fontSize=" + element.fontSize;
                if (element.type == "Image") after += ", sprite='" + Limit(element.spritePath) + "'";
                if (element.type == "Button") after += ", button label='" + Limit(element.text) + "'";

                AddOperation(result, found ? "Update" : "Add", id, element.id, before + " -> " + after);
                UIWPlannedOperation elementOperation = result.Operations[result.Operations.Count - 1];
                List<string> dependencyOperationIds = AddRequiredComponentOperations(element, found ? current : null, null, null, id, result, requiredOperationsById);
                AddDependency(elementOperation, canvasDependency, "The Canvas must exist before this UI part can be parented under it.");
                if (element.type == "Button")
                    for (int d = 0; d < eventSystemDependencies.Count; d++)
                        AddDependency(elementOperation, eventSystemDependencies[d], "Buttons need the scene's EventSystem and input module to receive clicks.");
                for (int d = 0; d < dependencyOperationIds.Count; d++)
                    AddDependency(elementOperation, dependencyOperationIds[d], "Unity requires this supporting component for the UI component on this object.");
                if (!string.IsNullOrEmpty(element.parentId) && element.parentId != document.canvas.id)
                    AddDependency(elementOperation, "element:" + element.parentId, "The parent UI part must exist before this child can be placed under it.");

                AddConfiguredComponentOperations(element, current, found, id, result, requiredOperationsById);
            }
        }

        private static void AddConfiguredComponentOperations(UIWElement element, GameObject current, bool elementExists,
            string elementOperationId, UIWPreflightResult result, Dictionary<string, UIWPlannedOperation> requiredOperationsById)
        {
            AddConfiguredComponentOperations(element, element.scripts, "script", current, elementExists, elementOperationId, result, requiredOperationsById);
            AddConfiguredComponentOperations(element, element.components, "component", current, elementExists, elementOperationId, result, requiredOperationsById);
        }

        private static void AddConfiguredComponentOperations(UIWElement element, List<UIWComponentConfig> configs, string listName,
            GameObject current, bool elementExists, string elementOperationId, UIWPreflightResult result,
            Dictionary<string, UIWPlannedOperation> requiredOperationsById)
        {
            if (configs == null) return;
            for (int i = 0; i < configs.Count; i++)
            {
                UIWComponentConfig config = configs[i];
                if (config == null || string.IsNullOrWhiteSpace(config.className)) continue;
                Type componentType;
                string error;
                bool componentExists = elementExists && UIWScriptBinder.TryResolveComponentType(config.className, out componentType, out error) && current.GetComponent(componentType) != null;
                int fieldCount = config.fields == null ? 0 : config.fields.Count;
                string fieldNames = fieldCount == 0 ? string.Empty : ": " + string.Join(", ", GetConfiguredFieldNames(config.fields).ToArray());
                string operationId = "configured:" + element.id + ":" + listName + ":" + config.className;
                AddOperation(result, componentExists ? "Update component" : "Add component", operationId, element.id,
                    (componentExists ? "Configure existing " : "Attach ") + config.className + " on element " + element.id + fieldNames + ".");
                UIWPlannedOperation componentOperation = result.Operations[result.Operations.Count - 1];
                componentOperation.ConfiguredOptions = fieldCount == 0 ? string.Empty : string.Join(", ", GetConfiguredFieldNames(config.fields).ToArray());
                AddDependency(componentOperation, elementOperationId, "The UI object must exist before this component can be attached and configured.");
                UIWComponentConfig scriptConfig = listName == "script" ? config : null;
                UIWComponentConfig componentConfig = listName == "component" ? config : null;
                List<string> requiredIds = AddRequiredComponentOperations(element, current, scriptConfig, componentConfig, operationId, result, requiredOperationsById);
                for (int r = 0; r < requiredIds.Count; r++)
                    AddDependency(componentOperation, requiredIds[r], "Unity requires this supporting component for " + ShortTypeName(config.className) + " to work.");
            }
        }

        private static List<string> AddRequiredComponentOperations(UIWElement element, GameObject existingObject,
            UIWComponentConfig scriptConfig, UIWComponentConfig componentConfig, string requiringOperationId, UIWPreflightResult result,
            Dictionary<string, UIWPlannedOperation> requiredOperationsById)
        {
            List<UIWRequiredComponentInfo> requiredTypes = FindUnsatisfiedRequireComponents(element, existingObject, scriptConfig, componentConfig);
            var operationIds = new List<string>(requiredTypes.Count);
            for (int i = 0; i < requiredTypes.Count; i++)
            {
                Type requiredType = requiredTypes[i].ComponentType;
                string dependencyId = "requirecomponent:" + element.id + ":" + requiredType.FullName;
                operationIds.Add(dependencyId);
                UIWPlannedOperation dependency;
                if (!requiredOperationsById.TryGetValue(dependencyId, out dependency))
                {
                    AddOperation(result, "Unity dependency", dependencyId, element.id,
                        "Unity will add required Component '" + requiredType.FullName + "' when the configured component is attached.");
                    dependency = result.Operations[result.Operations.Count - 1];
                    requiredOperationsById.Add(dependencyId, dependency);
                }
                for (int owner = 0; owner < requiredTypes[i].RequiredBy.Count; owner++)
                {
                    string ownerName = ShortTypeName(requiredTypes[i].RequiredBy[owner].FullName);
                    if (!dependency.RequiredByComponentNames.Contains(ownerName)) dependency.RequiredByComponentNames.Add(ownerName);
                }
                if (!string.IsNullOrWhiteSpace(requiringOperationId) && !dependency.RequiredByOperationIds.Contains(requiringOperationId))
                    dependency.RequiredByOperationIds.Add(requiringOperationId);
            }
            return operationIds;
        }

        private static void AddDependency(UIWPlannedOperation operation, string dependencyId, string reason)
        {
            if (operation == null || string.IsNullOrWhiteSpace(dependencyId)) return;
            if (!operation.DependsOn.Contains(dependencyId)) operation.DependsOn.Add(dependencyId);
            operation.DependencyReasons[dependencyId] = reason;
        }

        private static List<string> GetConfiguredFieldNames(List<UIWScriptField> fields)
        {
            var names = new List<string>(fields.Count);
            for (int i = 0; i < fields.Count; i++)
                if (fields[i] != null && !string.IsNullOrWhiteSpace(fields[i].property)) names.Add(fields[i].property);
            return names;
        }

        private static string ElementName(UIWElement element)
        {
            return string.IsNullOrWhiteSpace(element.name) ? element.type : element.name;
        }

        private static string ShortTypeName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "component";
            int separator = Math.Max(fullName.LastIndexOf('.'), fullName.LastIndexOf('+'));
            return separator >= 0 ? fullName.Substring(separator + 1) : fullName;
        }

        private static void DecorateOperations(UIWDocument document, UIWPreflightResult result)
        {
            var elementsById = new Dictionary<string, UIWElement>(document.elements.Count, StringComparer.Ordinal);
            for (int i = 0; i < document.elements.Count; i++) elementsById[document.elements[i].id] = document.elements[i];

            for (int i = 0; i < result.Operations.Count; i++)
            {
                UIWPlannedOperation operation = result.Operations[i];
                if (operation.Id.StartsWith("v4-event:", StringComparison.Ordinal)) continue;
                UIWElement element;
                bool isCanvas = operation.TargetId == document.canvas.id;
                bool hasElement = elementsById.TryGetValue(operation.TargetId, out element);

                if (isCanvas)
                {
                    operation.SelectionGroupKey = "@uiw:canvas-input-setup";
                    operation.SelectionGroupLabel = "Canvas and input setup";
                }
                else if (hasElement && !string.IsNullOrWhiteSpace(element.buildGroup))
                {
                    string groupName = element.buildGroup.Trim();
                    operation.SelectionGroupKey = "@uiw:author:" + groupName.ToUpperInvariant();
                    operation.SelectionGroupLabel = groupName;
                }

                string targetName = hasElement ? ElementName(element) : isCanvas ? "Canvas" : "EventSystem";
                string action = operation.Kind;
                string typeName = hasElement ? element.type : "";
                if (operation.Kind == "Unity dependency")
                {
                    string requiredType = ExtractQuotedType(operation.Summary);
                    operation.DisplayLabel = "Required " + ShortTypeName(requiredType) + " for " + targetName;
                    operation.DependencyReason = operation.RequiredByComponentNames.Count == 0
                        ? "Unity automatically adds this component to " + targetName + " because another component requires it."
                        : "Unity requires this on the same object for " + string.Join(", ", operation.RequiredByComponentNames.ToArray()) + " to work. Unity adds it automatically when those components are attached.";
                    operation.DisplaySummary = operation.DependencyReason;
                }
                else if (operation.Id.StartsWith("configured:", StringComparison.Ordinal))
                {
                    string typeLabel = ShortTypeName(ExtractConfiguredClass(operation.Id));
                    int fieldCount = CountConfiguredFields(operation.Summary);
                    operation.DisplayLabel = action + ": " + typeLabel + " on " + targetName;
                    operation.DisplaySummary = fieldCount == 0
                        ? "Attaches this component to " + targetName + "."
                        : "Attaches this component to " + targetName + " and sets: " + operation.ConfiguredOptions + ".";
                }
                else if (operation.Id.StartsWith("canvas:", StringComparison.Ordinal))
                {
                    operation.DisplayLabel = action + ": Canvas";
                    operation.DisplaySummary = "Sets up the UI canvas and reference-resolution scaling.";
                }
                else if (operation.Id.StartsWith("event-system:add:", StringComparison.Ordinal))
                {
                    operation.DisplayLabel = "Add UI input setup";
                    operation.DisplaySummary = "Adds Unity's UI event handling setup so interactive controls can receive input.";
                }
                else if (operation.Id.StartsWith("input-module:add:", StringComparison.Ordinal))
                {
                    operation.DisplayLabel = "Add UI input component";
                    operation.DisplaySummary = "Adds the project's current UI input module to the existing EventSystem.";
                }
                else if (operation.Id.StartsWith("legacy-input:disable:", StringComparison.Ordinal))
                {
                    operation.DisplayLabel = "Disable old UI input component";
                    operation.DisplaySummary = "Disables the existing legacy input component. Review this scene-level change carefully.";
                }
                else if (operation.Id.StartsWith("event-system:existing:", StringComparison.Ordinal))
                {
                    operation.DisplayLabel = "Keep existing UI input setup";
                    operation.DisplaySummary = "Keeps the active scene's current EventSystem and input component.";
                }
                else if (hasElement)
                {
                    operation.DisplayLabel = action + " " + typeName + ": " + targetName;
                    operation.DisplaySummary = DescribeElementChange(element, action);
                }
                else
                {
                    operation.DisplayLabel = action + ": " + targetName;
                    operation.DisplaySummary = operation.Summary;
                }
            }
        }

        private static string DescribeElementChange(UIWElement element, string action)
        {
            string verb = action == "Add" ? "Creates" : "Updates";
            string name = "'" + ElementName(element) + "'";
            if (element.type == "Button")
                return verb + " the " + name + " button, its appearance, and its configured label.";
            if (element.type == "Text")
                return verb + " the " + name + " text, layout, size, and color.";
            if (element.type == "Image")
                return verb + " the " + name + " image, layout, tint, and Sprite reference.";
            return verb + " the " + name + " UI object and its layout.";
        }

        private static string ExtractQuotedType(string summary)
        {
            int start = summary.IndexOf('\'');
            if (start < 0) return "required component";
            int end = summary.IndexOf('\'', start + 1);
            return end > start ? summary.Substring(start + 1, end - start - 1) : "required component";
        }

        private static string ExtractConfiguredClass(string operationId)
        {
            int start = operationId.IndexOf(":script:", StringComparison.Ordinal);
            int segmentLength = ":script:".Length;
            if (start < 0) { start = operationId.IndexOf(":component:", StringComparison.Ordinal); segmentLength = ":component:".Length; }
            return start < 0 ? operationId : operationId.Substring(start + segmentLength);
        }

        private static int CountConfiguredFields(string summary)
        {
            int colon = summary.LastIndexOf(": ", StringComparison.Ordinal);
            if (colon < 0) return 0;
            string fields = summary.Substring(colon + 2).TrimEnd('.');
            if (fields.Length == 0) return 0;
            int count = 1;
            for (int i = 0; i < fields.Length; i++) if (fields[i] == ',') count++;
            return count;
        }

        private static void ReportUnmatchedIdentities(UIWDocument document, Dictionary<string, GameObject> existing, UIWPreflightResult result)
        {
            var requested = new HashSet<string>(StringComparer.Ordinal) { document.canvas.id };
            for (int i = 0; i < document.elements.Count; i++) requested.Add(document.elements[i].id);
            var unmatched = new List<KeyValuePair<string, GameObject>>();
            foreach (KeyValuePair<string, GameObject> pair in existing)
                if (!requested.Contains(pair.Key)) unmatched.Add(pair);
            unmatched.Sort((left, right) => string.Compare(left.Key, right.Key, StringComparison.Ordinal));
            if (unmatched.Count > 0)
            {
                var details = new StringBuilder();
                int shown = Math.Min(unmatched.Count, 20);
                for (int i = 0; i < shown; i++)
                {
                    if (i > 0) details.Append("; ");
                    details.Append(unmatched[i].Key).Append(" ('").Append(unmatched[i].Value.name).Append("')");
                }
                if (unmatched.Count > shown) details.Append("; and ").Append(unmatched.Count - shown).Append(" more");
                Add(result, UIWDiagnosticSeverity.Info, "UIW4006", "scene/ownership",
                    unmatched.Count + " marked scene object(s) do not match this document: " + details + ". They are left untouched; the current identity system cannot prove which document owns them.");
            }
        }

        private static int IndexOfElement(UIWDocument document, string id)
        {
            for (int i = 0; i < document.elements.Count; i++)
                if (document.elements[i].id == id) return i;
            return -1;
        }

        private static string DescribeCanvas(GameObject gameObject)
        {
            Canvas canvas = gameObject.GetComponent<Canvas>();
            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            return "Existing '" + gameObject.name + "' Canvas=" + (canvas == null ? "missing" : canvas.renderMode.ToString()) +
                ", CanvasScaler=" + (scaler == null ? "missing" : scaler.uiScaleMode.ToString());
        }

        private static string DescribeElement(GameObject gameObject)
        {
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            if (rect == null) return "Existing '" + gameObject.name + "' without RectTransform";
            string parentId = "<unmarked parent>";
            UIWElementIdentity parentIdentity = gameObject.transform.parent == null ? null : gameObject.transform.parent.GetComponent<UIWElementIdentity>();
            if (parentIdentity != null) parentId = parentIdentity.Id;
            Component[] components = gameObject.GetComponents<Component>();
            var componentNames = new List<string>(components.Length);
            for (int i = 0; i < components.Length; i++)
                componentNames.Add(components[i] == null ? "<missing script>" : components[i].GetType().FullName);
            return "Existing '" + gameObject.name + "', parent=" + parentId + ", position=" + FormatVector2(rect.anchoredPosition) +
                ", size=" + FormatVector2(rect.sizeDelta) + ", components=[" + string.Join(", ", componentNames.ToArray()) + "]";
        }

        private static string FormatVector2(Vector2 value)
        {
            return "(" + value.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                value.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }

        private static List<UIWRequiredComponentInfo> FindUnsatisfiedRequireComponents(UIWElement element, GameObject existingObject,
            UIWComponentConfig scriptConfig, UIWComponentConfig componentConfig)
        {
            var available = new List<Type>();
            available.Add(typeof(RectTransform));
            var pending = new Queue<Type>();
            if (element.type == "Text") { available.Add(typeof(Text)); pending.Enqueue(typeof(Text)); }
            else if (element.type == "Image") { available.Add(typeof(Image)); pending.Enqueue(typeof(Image)); }
            else if (element.type == "Button")
            {
                available.Add(typeof(Button));
                available.Add(typeof(Image));
                available.Add(typeof(Text)); // the generated label child
                pending.Enqueue(typeof(Button));
                pending.Enqueue(typeof(Image));
                pending.Enqueue(typeof(Text));
            }
            EnqueueConfiguredType(scriptConfig, available, pending);
            EnqueueConfiguredType(componentConfig, available, pending);

            if (existingObject != null)
            {
                Component[] attached = existingObject.GetComponents<Component>();
                for (int i = 0; i < attached.Length; i++)
                    if (attached[i] != null) available.Add(attached[i].GetType());
            }

            var visited = new HashSet<Type>();
            var missing = new List<UIWRequiredComponentInfo>();
            var missingByType = new Dictionary<Type, UIWRequiredComponentInfo>();
            while (pending.Count > 0)
            {
                Type current = pending.Dequeue();
                if (current == null || !visited.Add(current)) continue;
                List<Type> required;
                string error;
                if (!UIWScriptBinder.TryGetRequiredComponentTypes(current.AssemblyQualifiedName, out required, out error)) continue;
                for (int i = 0; i < required.Count; i++)
                {
                    Type requiredType = required[i];
                    UIWRequiredComponentInfo missingInfo;
                    if (missingByType.TryGetValue(requiredType, out missingInfo))
                    {
                        if (!missingInfo.RequiredBy.Contains(current)) missingInfo.RequiredBy.Add(current);
                        continue;
                    }
                    bool satisfied = false;
                    for (int a = 0; a < available.Count; a++)
                        if (requiredType.IsAssignableFrom(available[a])) { satisfied = true; break; }
                    if (satisfied) continue;
                    missingInfo = new UIWRequiredComponentInfo { ComponentType = requiredType };
                    missingInfo.RequiredBy.Add(current);
                    missingByType.Add(requiredType, missingInfo);
                    missing.Add(missingInfo);
                    available.Add(requiredType);
                    pending.Enqueue(requiredType);
                }
            }
            return missing;
        }

        private static void EnqueueConfiguredType(UIWComponentConfig config, List<Type> available, Queue<Type> pending)
        {
            if (config != null && !string.IsNullOrWhiteSpace(config.className))
            {
                Type type;
                string error;
                if (UIWScriptBinder.TryResolveComponentType(config.className, out type, out error))
                {
                    available.Add(type);
                    pending.Enqueue(type);
                }
            }
        }

        private static string Limit(string value)
        {
            if (value == null) return string.Empty;
            const int maxLength = 96;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "…[truncated in summary]";
        }

        private static int CompareIdentityLocation(UIWElementIdentity left, UIWElementIdentity right)
        {
            int byId = string.Compare(left == null ? string.Empty : left.Id, right == null ? string.Empty : right.Id, StringComparison.Ordinal);
            if (byId != 0) return byId;
            return string.Compare(left == null ? string.Empty : GetHierarchyKey(left.transform),
                right == null ? string.Empty : GetHierarchyKey(right.transform), StringComparison.Ordinal);
        }

        private static int CompareEventSystemLocation(EventSystem left, EventSystem right)
        {
            return string.Compare(left == null ? string.Empty : GetHierarchyKey(left.transform),
                right == null ? string.Empty : GetHierarchyKey(right.transform), StringComparison.Ordinal);
        }

        private static string GetHierarchyKey(Transform transform)
        {
            if (transform == null) return string.Empty;
            var segments = new Stack<string>();
            while (transform != null)
            {
                segments.Push(transform.GetSiblingIndex().ToString("D8", System.Globalization.CultureInfo.InvariantCulture) + ":" + transform.name);
                transform = transform.parent;
            }
            return string.Join("/", segments.ToArray());
        }

        private static List<T> FindSceneComponents<T>(Scene scene) where T : Component
        {
            var found = new List<T>();
            if (!scene.IsValid() || !scene.isLoaded) return found;
            GameObject[] roots = scene.GetRootGameObjects();
            var pending = new Stack<Transform>(roots.Length);
            for (int i = roots.Length - 1; i >= 0; i--)
                if (roots[i] != null) pending.Push(roots[i].transform);
            while (pending.Count > 0)
            {
                Transform current = pending.Pop();
                T component = current.GetComponent<T>();
                if (component != null) found.Add(component);
                for (int i = current.childCount - 1; i >= 0; i--)
                    pending.Push(current.GetChild(i));
            }
            return found;
        }

        private static void AddOperation(UIWPreflightResult result, string kind, string id, string targetId, string summary)
        {
            RegisterOperation(result, new UIWPlannedOperation { Kind = kind, Id = id, TargetId = targetId, Summary = summary });
        }

        private static void RegisterOperation(UIWPreflightResult result, UIWPlannedOperation operation)
        {
            result.Operations.Add(operation);
            if (!string.IsNullOrEmpty(operation.Id)) result.OperationById[operation.Id] = operation;
        }

        private static void Add(UIWPreflightResult result, UIWDiagnosticSeverity severity, string code, string location, string message)
        {
            result.Diagnostics.Add(new UIWPreflightDiagnostic { Severity = severity, Code = code, Location = location, Message = message });
        }
    }
}
