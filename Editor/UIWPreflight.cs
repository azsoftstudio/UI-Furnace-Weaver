using System;
using System.Collections.Generic;
using System.Text;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
                if (error != null && error.IndexOf("schemaVersion '4'", StringComparison.OrdinalIgnoreCase) >= 0)
                    error += " Schema 4 is currently a design draft; this prototype preflight accepts schema versions 1–3.";
                Add(result, UIWDiagnosticSeverity.Error, "UIW1002", "document", error);
                return result;
            }
            result.Document = document;

            if (document.schemaVersion == 4)
            {
                Add(result, UIWDiagnosticSeverity.Error, "UIW1003", "document/schemaVersion",
                    "Schema 4 parsed and passed structural validation, but the current review planner and scene builder still apply schema 1–3 documents only. No scene changes were made.");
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
            result.Operations.Add(new UIWPlannedOperation { Kind = kind, Id = id, TargetId = targetId, Summary = summary });
        }

        private static void Add(UIWPreflightResult result, UIWDiagnosticSeverity severity, string code, string location, string message)
        {
            result.Diagnostics.Add(new UIWPreflightDiagnostic { Severity = severity, Code = code, Location = location, Message = message });
        }
    }
}
