using System;
using System.Collections.Generic;
using System.Globalization;

namespace AZSoftStudio.UIWeaver
{
    /// <summary>Schema 4 document wrapper. The JSON tree retains native JSON property values without coercing them to strings.</summary>
    [Serializable]
    public sealed class UIWDocumentV4
    {
        public UIWJsonValue Root;

        public static bool TryParse(string json, out UIWDocumentV4 document, out string error)
        {
            document = null;
            UIWJsonValue root;
            if (!UIWJsonValue.TryParse(json, out root, out error)) return false;
            document = new UIWDocumentV4 { Root = root };
            if (!document.Validate(out error)) { document = null; return false; }
            return true;
        }

        public string ToJson(bool prettyPrint = true) { return Root == null ? "{}" : Root.ToJson(prettyPrint); }

        public bool Validate(out string error)
        {
            error = null;
            if (Root == null || Root.Kind != UIWJsonValue.ValueKind.Object)
                return Fail("A schema 4 UIW document must be a JSON object.", out error);
            if (!ValidateKeys(Root, new[] { "format", "schemaVersion", "version", "name", "requirements", "sceneReferences", "objects", "events" }, "document", out error)) return false;
            if (!StringValue(Root.Get("format"), "uiw")) return Fail("Unsupported document format. Expected \"uiw\".", out error);
            double schema;
            if (!NumberValue(Root.Get("schemaVersion"), out schema) || schema != 4)
                return Fail("This document must declare schemaVersion 4.", out error);
            string version;
            if (!ReadString(Root.Get("version"), out version) || !IsSemanticVersion(version))
                return Fail("Document version must use MAJOR.MINOR.PATCH, for example 1.0.0.", out error);
            string name;
            if (!ReadString(Root.Get("name"), out name) || string.IsNullOrWhiteSpace(name))
                return Fail("Document name is required and cannot be blank.", out error);

            UIWJsonValue objects = Root.Get("objects");
            if (objects == null || objects.Kind != UIWJsonValue.ValueKind.Array || objects.Items.Count == 0)
                return Fail("Schema 4 needs at least one object in the objects array.", out error);

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var objectById = new Dictionary<string, UIWJsonValue>(StringComparer.Ordinal);
            var parents = new Dictionary<string, string>(StringComparer.Ordinal);
            var siblingSets = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            var componentOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            var sceneReferenceIds = new HashSet<string>(StringComparer.Ordinal);
            if (Root.Has("requirements") && !ValidateRequirements(Root.Get("requirements"), out error)) return false;
            if (Root.Has("sceneReferences") && !ValidateSceneReferences(Root.Get("sceneReferences"), sceneReferenceIds, out error)) return false;
            int canvasCount = 0;
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue item = objects.Items[i];
                string location = "objects[" + i + "]";
                if (item == null || item.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " must be an object.", out error);
                if (!ValidateKeys(item, new[] { "id", "parentId", "siblingIndex", "name", "buildGroup", "active", "rectTransform", "canvas", "components" }, location, out error)) return false;
                string id;
                if (!ReadString(item.Get("id"), out id) || !ValidId(id)) return Fail(location + ".id must be a non-empty string of at most 128 characters.", out error);
                if (!ids.Add(id)) return Fail("Duplicate document ID '" + id + "'. Object and component IDs must be unique.", out error);
                objectById.Add(id, item);

                string objectName;
                if (!ReadString(item.Get("name"), out objectName) || string.IsNullOrWhiteSpace(objectName)) return Fail(location + ".name is required.", out error);
                UIWJsonValue group = item.Get("buildGroup");
                if (group != null && (group.Kind != UIWJsonValue.ValueKind.String || group.Scalar.Length > 128)) return Fail(location + ".buildGroup must be a string no longer than 128 characters.", out error);
                if (item.Get("active") == null || item.Get("active").Kind != UIWJsonValue.ValueKind.Boolean) return Fail(location + ".active must be true or false.", out error);

                UIWJsonValue parent = item.Get("parentId");
                if (parent == null || (parent.Kind != UIWJsonValue.ValueKind.Null && parent.Kind != UIWJsonValue.ValueKind.String))
                    return Fail(location + ".parentId must be null or an object ID string.", out error);
                string parentId = parent.Kind == UIWJsonValue.ValueKind.String ? parent.Scalar : null;
                parents.Add(id, parentId);

                double sibling;
                if (!NumberValue(item.Get("siblingIndex"), out sibling) || sibling < 0 || sibling > int.MaxValue || Math.Floor(sibling) != sibling)
                    return Fail(location + ".siblingIndex must be a non-negative integer.", out error);
                string siblingKey = parentId ?? "<scene-root>";
                HashSet<int> indices;
                if (!siblingSets.TryGetValue(siblingKey, out indices)) siblingSets.Add(siblingKey, indices = new HashSet<int>());
                if (!indices.Add((int)sibling)) return Fail("Objects under parent '" + siblingKey + "' have duplicate siblingIndex " + sibling + ".", out error);

                if (!ValidateRectTransform(item.Get("rectTransform"), location + ".rectTransform", out error)) return false;
                UIWJsonValue canvas = item.Get("canvas");
                if (canvas != null)
                {
                    canvasCount++;
                    if (canvas.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + ".canvas must be an object.", out error);
                    if (!ValidateCanvas(canvas, location + ".canvas", out error)) return false;
                }
                if (!ValidateComponents(item.Get("components"), ids, componentOwners, id, location + ".components", out error)) return false;
            }

            if (canvasCount == 0) return Fail("At least one object must define a Canvas.", out error);
            if (!ValidateHierarchy(objectById, parents, out error)) return false;

            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue item = objects.Items[i];
                string location = "objects[" + i + "]";
                UIWJsonValue canvas = item.Get("canvas");
                if (canvas != null && canvas.Has("worldCamera") &&
                    !ValidateValueReference(canvas.Get("worldCamera"), objectById, componentOwners, sceneReferenceIds, location + ".canvas.worldCamera", out error)) return false;
                UIWJsonValue components = item.Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                {
                    UIWJsonValue properties = components.Items[c].Get("properties");
                    for (int p = 0; p < properties.Items.Count; p++)
                    {
                        UIWJsonValue property = properties.Items[p];
                        if (!ValidateJsonValue(property.Get("value"), objectById, componentOwners, sceneReferenceIds,
                                location + ".components[" + c + "].properties[" + p + "].value", out error)) return false;
                    }
                }
            }
            if (Root.Has("events") && !ValidateEvents(Root.Get("events"), ids, objectById, componentOwners, sceneReferenceIds, out error)) return false;
            return true;
        }

        private static bool ValidateRequirements(UIWJsonValue requirements, out string error)
        {
            error = null;
            if (requirements == null || requirements.Kind != UIWJsonValue.ValueKind.Array)
                return Fail("requirements must be an array when present.", out error);
            for (int i = 0; i < requirements.Items.Count; i++)
            {
                UIWJsonValue item = requirements.Items[i];
                string location = "requirements[" + i + "]";
                if (item == null || item.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " must be an object.", out error);
                if (!ValidateKeys(item, new[] { "kind", "id", "version", "reason" }, location, out error)) return false;
                string kind, id, reason;
                if (!ReadString(item.Get("kind"), out kind) || (kind != "package" && kind != "assembly")) return Fail(location + ".kind must be 'package' or 'assembly'.", out error);
                if (!ReadString(item.Get("id"), out id) || string.IsNullOrWhiteSpace(id)) return Fail(location + ".id is required.", out error);
                if (!ReadString(item.Get("reason"), out reason)) return Fail(location + ".reason must be a string.", out error);
                if (item.Has("version") && !ReadString(item.Get("version"), out _)) return Fail(location + ".version must be a string when present.", out error);
            }
            return true;
        }

        private static bool ValidateSceneReferences(UIWJsonValue references, HashSet<string> referenceIds, out string error)
        {
            error = null;
            if (references == null || references.Kind != UIWJsonValue.ValueKind.Array)
                return Fail("sceneReferences must be an array when present.", out error);
            for (int i = 0; i < references.Items.Count; i++)
            {
                UIWJsonValue item = references.Items[i];
                string location = "sceneReferences[" + i + "]";
                if (item == null || item.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " must be an object.", out error);
                if (!ValidateKeys(item, new[] { "id", "expectedType", "description", "required" }, location, out error)) return false;
                string id, expectedType, description;
                if (!ReadString(item.Get("id"), out id) || !ValidId(id)) return Fail(location + ".id must be a non-empty string of at most 128 characters.", out error);
                if (!referenceIds.Add(id)) return Fail("Duplicate scene reference ID '" + id + "'.", out error);
                if (!ReadString(item.Get("expectedType"), out expectedType)) return Fail(location + ".expectedType must be a string.", out error);
                if (!ReadString(item.Get("description"), out description)) return Fail(location + ".description must be a string.", out error);
                if (item.Has("required") && (item.Get("required") == null || item.Get("required").Kind != UIWJsonValue.ValueKind.Boolean))
                    return Fail(location + ".required must be true or false when present.", out error);
            }
            return true;
        }

        private static bool ValidateHierarchy(Dictionary<string, UIWJsonValue> objectById,
            Dictionary<string, string> parents, out string error)
        {
            error = null;
            foreach (KeyValuePair<string, string> entry in parents)
                if (entry.Value != null && !objectById.ContainsKey(entry.Value))
                    return Fail("Object '" + entry.Key + "' references missing parent ID '" + entry.Value + "'.", out error);

            // Parent links form a single-parent graph. Memoize completed paths so validation is O(n)
            // instead of walking the same ancestor chain independently for every object.
            var state = new Dictionary<string, byte>(parents.Count, StringComparer.Ordinal);
            var underCanvasById = new Dictionary<string, bool>(parents.Count, StringComparer.Ordinal);
            var path = new List<string>();
            foreach (KeyValuePair<string, string> entry in parents)
            {
                path.Clear();
                string current = entry.Key;
                while (current != null)
                {
                    byte currentState;
                    if (state.TryGetValue(current, out currentState))
                    {
                        if (currentState == 1) return Fail("The hierarchy containing object '" + entry.Key + "' has a parent cycle.", out error);
                        break;
                    }
                    state.Add(current, 1);
                    path.Add(current);
                    current = parents[current];
                }

                for (int i = path.Count - 1; i >= 0; i--)
                {
                    string id = path[i];
                    string parentId = parents[id];
                    bool hasCanvas = objectById[id].Get("canvas") != null;
                    bool underCanvas = hasCanvas || parentId != null && underCanvasById[parentId];
                    if (!underCanvas) return Fail("Object '" + id + "' is not under a Canvas object.", out error);
                    underCanvasById.Add(id, underCanvas);
                    state[id] = 2;
                }
            }
            return true;
        }

        private static bool ValidateComponents(UIWJsonValue components, HashSet<string> ids,
            Dictionary<string, string> componentOwners, string ownerId, string location, out string error)
        {
            error = null;
            if (components == null || components.Kind != UIWJsonValue.ValueKind.Array) return Fail(location + " must be an array.", out error);
            for (int i = 0; i < components.Items.Count; i++)
            {
                UIWJsonValue component = components.Items[i];
                string componentLocation = location + "[" + i + "]";
                if (component == null || component.Kind != UIWJsonValue.ValueKind.Object) return Fail(componentLocation + " must be an object.", out error);
                if (!ValidateKeys(component, new[] { "id", "type", "assembly", "properties" }, componentLocation, out error)) return false;
                string id, type;
                if (!ReadString(component.Get("id"), out id) || !ValidId(id)) return Fail(componentLocation + ".id must be a non-empty string of at most 128 characters.", out error);
                if (!ids.Add(id)) return Fail("Duplicate document ID '" + id + "'. Object and component IDs must be unique.", out error);
                componentOwners.Add(id, ownerId);
                if (!ReadString(component.Get("type"), out type) || string.IsNullOrWhiteSpace(type)) return Fail(componentLocation + ".type is required.", out error);
                if (component.Has("assembly"))
                {
                    string assembly;
                    if (!ReadString(component.Get("assembly"), out assembly) || string.IsNullOrWhiteSpace(assembly))
                        return Fail(componentLocation + ".assembly must be a non-empty string when present.", out error);
                }
                UIWJsonValue properties = component.Get("properties");
                if (properties == null || properties.Kind != UIWJsonValue.ValueKind.Array) return Fail(componentLocation + ".properties must be an array.", out error);
                var paths = new HashSet<string>(StringComparer.Ordinal);
                for (int p = 0; p < properties.Items.Count; p++)
                {
                    UIWJsonValue property = properties.Items[p];
                    string path;
                    if (property == null || property.Kind != UIWJsonValue.ValueKind.Object || !ReadString(property.Get("path"), out path) || string.IsNullOrWhiteSpace(path))
                        return Fail(componentLocation + ".properties[" + p + "].path is required.", out error);
                    if (!ValidateKeys(property, new[] { "path", "value" }, componentLocation + ".properties[" + p + "]", out error)) return false;
                    if (!property.Has("value")) return Fail(componentLocation + ".properties[" + p + "].value is required (use JSON null for an explicit null value).", out error);
                    if (!paths.Add(path)) return Fail(componentLocation + " configures property '" + path + "' more than once.", out error);
                }
            }
            return true;
        }

        private static bool ValidateEvents(UIWJsonValue events, HashSet<string> ids,
            Dictionary<string, UIWJsonValue> objects, Dictionary<string, string> componentOwners,
            HashSet<string> sceneReferenceIds, out string error)
        {
            error = null;
            if (events == null || events.Kind != UIWJsonValue.ValueKind.Array) return Fail("events must be an array when present.", out error);
            for (int i = 0; i < events.Items.Count; i++)
            {
                UIWJsonValue item = events.Items[i];
                string location = "events[" + i + "]";
                if (item == null || item.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " must be an object.", out error);
                if (!ValidateKeys(item, new[] { "id", "source", "target", "mode", "argument", "callState" }, location, out error)) return false;
                string id, mode, callState;
                if (!ReadString(item.Get("id"), out id) || !ValidId(id)) return Fail(location + ".id must be a non-empty string of at most 128 characters.", out error);
                if (!ids.Add(id)) return Fail("Duplicate document ID '" + id + "'. Object, component, and event IDs must be unique.", out error);
                if (!ReadString(item.Get("mode"), out mode) ||
                    (mode != "dynamic" && mode != "void" && mode != "object" && mode != "int" && mode != "float" && mode != "string" && mode != "bool"))
                    return Fail(location + ".mode is missing or unsupported.", out error);
                if (!ReadString(item.Get("callState"), out callState) ||
                    (callState != "runtimeOnly" && callState != "editorAndRuntime" && callState != "off"))
                    return Fail(location + ".callState is missing or unsupported.", out error);
                if ((mode == "dynamic" || mode == "void") == item.Has("argument"))
                    return Fail(location + ((mode == "dynamic" || mode == "void")
                        ? ".argument must be omitted for dynamic and void event calls."
                        : ".argument is required for this event call mode."), out error);
                if (item.Has("argument") && !ValidateJsonValue(item.Get("argument"), objects, componentOwners, sceneReferenceIds, location + ".argument", out error)) return false;

                UIWJsonValue source = item.Get("source");
                if (source == null || source.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + ".source must be an object.", out error);
                if (!ValidateKeys(source, new[] { "objectId", "componentId", "eventPath" }, location + ".source", out error)) return false;
                string sourceObjectId, sourceComponentId, eventPath;
                if (!ReadString(source.Get("objectId"), out sourceObjectId) || !ValidId(sourceObjectId) ||
                    !ReadString(source.Get("componentId"), out sourceComponentId) || !ValidId(sourceComponentId) ||
                    !ReadString(source.Get("eventPath"), out eventPath) || string.IsNullOrWhiteSpace(eventPath))
                    return Fail(location + ".source needs valid objectId, componentId, and eventPath values.", out error);
                string sourceOwner;
                if (!objects.ContainsKey(sourceObjectId) || !componentOwners.TryGetValue(sourceComponentId, out sourceOwner) || sourceOwner != sourceObjectId)
                    return Fail(location + ".source must reference an existing Component on its declared source object.", out error);

                UIWJsonValue target = item.Get("target");
                if (target == null || target.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + ".target must be an object.", out error);
                if (!ValidateKeys(target, new[] { "objectId", "componentId", "sceneReference", "component", "method" }, location + ".target", out error)) return false;
                string method;
                if (!ReadString(target.Get("method"), out method) || string.IsNullOrWhiteSpace(method))
                    return Fail(location + ".target.method is required.", out error);
                bool localTarget = target.Has("objectId") || target.Has("componentId");
                bool sceneTarget = target.Has("sceneReference") || target.Has("component");
                if (localTarget == sceneTarget) return Fail(location + ".target must use either an object/component pair or a sceneReference/component pair.", out error);
                if (localTarget)
                {
                    string objectId, componentId, ownerId;
                    if (!ReadString(target.Get("objectId"), out objectId) || !objects.ContainsKey(objectId) ||
                        !ReadString(target.Get("componentId"), out componentId) ||
                        !componentOwners.TryGetValue(componentId, out ownerId) || ownerId != objectId)
                        return Fail(location + ".target must reference an existing Component on its declared target object.", out error);
                }
                else
                {
                    string sceneReference, componentType;
                    if (!ReadString(target.Get("sceneReference"), out sceneReference) || !sceneReferenceIds.Contains(sceneReference) ||
                        !ReadString(target.Get("component"), out componentType) || string.IsNullOrWhiteSpace(componentType))
                        return Fail(location + ".target must reference a declared sceneReference and a component type.", out error);
                }
            }
            return true;
        }

        private static bool ValidateValueReference(UIWJsonValue value, Dictionary<string, UIWJsonValue> objects,
            Dictionary<string, string> componentOwners, HashSet<string> sceneReferenceIds, string location, out string error)
        {
            if (value == null || value.Kind != UIWJsonValue.ValueKind.Object || value.Properties.Count != 1)
                return Fail(location + " must be a single typed UIWeaver reference object.", out error);
            string key = value.Properties[0].Name;
            if (key != "$asset" && key != "$builtinAsset" && key != "$object" && key != "$transform" && key != "$component" && key != "$sceneReference" && key != "$enum")
                return Fail(location + " uses an unsupported reference kind '" + key + "'.", out error);
            return ValidateJsonValue(value, objects, componentOwners, sceneReferenceIds, location, out error);
        }

        private static bool ValidateJsonValue(UIWJsonValue value, Dictionary<string, UIWJsonValue> objects,
            Dictionary<string, string> componentOwners, HashSet<string> sceneReferenceIds, string location, out string error)
        {
            error = null;
            if (value == null) return Fail(location + " is missing a JSON value.", out error);
            if (value.Kind == UIWJsonValue.ValueKind.Array)
            {
                for (int i = 0; i < value.Items.Count; i++)
                    if (!ValidateJsonValue(value.Items[i], objects, componentOwners, sceneReferenceIds, location + "[" + i + "]", out error)) return false;
                return true;
            }
            if (value.Kind != UIWJsonValue.ValueKind.Object) return true;

            string marker = null;
            string[] markers = { "$asset", "$builtinAsset", "$object", "$transform", "$component", "$sceneReference", "$enum" };
            for (int i = 0; i < markers.Length; i++)
                if (value.Has(markers[i]))
                {
                    if (marker != null) return Fail(location + " cannot combine multiple typed reference markers.", out error);
                    marker = markers[i];
                }
            if (marker == null)
            {
                for (int i = 0; i < value.Properties.Count; i++)
                    if (!ValidateJsonValue(value.Properties[i].Value, objects, componentOwners, sceneReferenceIds,
                            location + "." + value.Properties[i].Name, out error)) return false;
                return true;
            }
            if (value.Properties.Count != 1) return Fail(location + " typed reference objects cannot contain additional properties.", out error);

            UIWJsonValue payload = value.Get(marker);
            if (marker == "$sceneReference" || marker == "$enum")
            {
                string key;
                if (!ReadString(payload, out key) || string.IsNullOrWhiteSpace(key)) return Fail(location + "." + marker + " must contain a non-empty string.", out error);
                if (marker == "$sceneReference" && !sceneReferenceIds.Contains(key)) return Fail(location + " references undeclared scene reference '" + key + "'.", out error);
                return true;
            }

            if (payload == null || payload.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + "." + marker + " must contain an object.", out error);
            if (marker == "$object")
            {
                if (!ValidateKeys(payload, new[] { "objectId" }, location + ".$object", out error)) return false;
                string objectId;
                if (!ReadString(payload.Get("objectId"), out objectId) || !objects.ContainsKey(objectId)) return Fail(location + " references missing object ID.", out error);
                return true;
            }
            if (marker == "$transform")
            {
                if (!ValidateKeys(payload, new[] { "objectId" }, location + ".$transform", out error)) return false;
                string objectId;
                if (!ReadString(payload.Get("objectId"), out objectId) || !objects.ContainsKey(objectId)) return Fail(location + " references a missing object's RectTransform.", out error);
                return true;
            }
            if (marker == "$component")
            {
                if (!ValidateKeys(payload, new[] { "componentId" }, location + ".$component", out error)) return false;
                string componentId;
                if (!ReadString(payload.Get("componentId"), out componentId) || !componentOwners.ContainsKey(componentId)) return Fail(location + " references missing component ID.", out error);
                return true;
            }
            if (marker == "$asset")
            {
                if (!ValidateKeys(payload, new[] { "guid", "fileId", "type" }, location + ".$asset", out error)) return false;
                string guid, fileId, assetType;
                if (!ReadString(payload.Get("guid"), out guid) || !IsAssetGuid(guid) ||
                    !ReadString(payload.Get("fileId"), out fileId) || string.IsNullOrWhiteSpace(fileId) ||
                    !ReadString(payload.Get("type"), out assetType) || string.IsNullOrWhiteSpace(assetType))
                    return Fail(location + ".$asset needs a 32-character GUID, fileId, and type.", out error);
                return true;
            }
            if (!ValidateKeys(payload, new[] { "resourcePath", "type" }, location + ".$builtinAsset", out error)) return false;
            string resourcePath, builtinType;
            if (!ReadString(payload.Get("resourcePath"), out resourcePath) || string.IsNullOrWhiteSpace(resourcePath) ||
                !ReadString(payload.Get("type"), out builtinType) || string.IsNullOrWhiteSpace(builtinType))
                return Fail(location + ".$builtinAsset needs resourcePath and type.", out error);
            return true;
        }

        private static bool IsAssetGuid(string value)
        {
            if (value == null || value.Length != 32) return false;
            for (int i = 0; i < value.Length; i++)
                if (!((value[i] >= '0' && value[i] <= '9') || (value[i] >= 'a' && value[i] <= 'f') || (value[i] >= 'A' && value[i] <= 'F'))) return false;
            return true;
        }

        private static bool ValidateRectTransform(UIWJsonValue rect, string location, out string error)
        {
            error = null;
            if (rect == null || rect.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " is required and must be an object.", out error);
            if (!ValidateKeys(rect, new[] { "anchorMin", "anchorMax", "pivot", "sizeMode", "sizeDelta", "offsetMin", "offsetMax", "anchoredPosition3D", "localRotationEuler", "localScale" }, location, out error)) return false;
            string mode;
            if (!ReadString(rect.Get("sizeMode"), out mode) || (mode != "sizeDelta" && mode != "offsets"))
                return Fail(location + ".sizeMode must be 'sizeDelta' or 'offsets'.", out error);
            if (!ValidateNormalizedVector(rect.Get("anchorMin")) || !ValidateNormalizedVector(rect.Get("anchorMax")) || !ValidateNormalizedVector(rect.Get("pivot")))
                return Fail(location + ".anchorMin, anchorMax, and pivot must contain x/y values from 0 through 1.", out error);
            string[] vectors = { "anchorMin", "anchorMax", "pivot", "anchoredPosition3D", "localRotationEuler", "localScale" };
            for (int i = 0; i < vectors.Length; i++)
            {
                UIWJsonValue vector = rect.Get(vectors[i]);
                int expected = vectors[i] == "anchoredPosition3D" || vectors[i] == "localRotationEuler" || vectors[i] == "localScale" ? 3 : 2;
                if (!ValidateVector(vector, expected)) return Fail(location + "." + vectors[i] + " must contain finite numeric " + (expected == 2 ? "x and y" : "x, y, and z") + " values.", out error);
            }
            if (mode == "sizeDelta" && !ValidateVector(rect.Get("sizeDelta"), 2)) return Fail(location + ".sizeDelta must contain finite x and y values when sizeMode is sizeDelta.", out error);
            if (mode == "offsets" && (!ValidateVector(rect.Get("offsetMin"), 2) || !ValidateVector(rect.Get("offsetMax"), 2)))
                return Fail(location + " needs finite offsetMin and offsetMax x/y values when sizeMode is offsets.", out error);
            if (mode == "sizeDelta" && (rect.Get("offsetMin") != null || rect.Get("offsetMax") != null)) return Fail(location + " cannot combine sizeDelta with offsets.", out error);
            if (mode == "offsets" && rect.Get("sizeDelta") != null) return Fail(location + " cannot combine offsets with sizeDelta.", out error);
            return true;
        }

        private static bool ValidateVector(UIWJsonValue value, int count)
        {
            if (value == null || value.Kind != UIWJsonValue.ValueKind.Object || value.Properties.Count != count) return false;
            string[] keys = count == 2 ? new[] { "x", "y" } : new[] { "x", "y", "z" };
            for (int i = 0; i < keys.Length; i++) { double number; if (!UnityFloatValue(value.Get(keys[i]), out number)) return false; }
            return true;
        }

        private static bool ValidateNormalizedVector(UIWJsonValue value)
        {
            if (value == null || value.Kind != UIWJsonValue.ValueKind.Object || value.Properties.Count != 2) return false;
            string[] keys = { "x", "y" };
            for (int i = 0; i < keys.Length; i++)
            {
                double number;
                if (!UnityFloatValue(value.Get(keys[i]), out number) || number < 0 || number > 1) return false;
            }
            return true;
        }

        private static bool ValidId(string value) { return !string.IsNullOrWhiteSpace(value) && value.Length <= 128; }

        private static bool ValidateCanvas(UIWJsonValue canvas, string location, out string error)
        {
            error = null;
            if (!ValidateKeys(canvas, new[] { "renderMode", "pixelPerfect", "worldCamera", "planeDistance", "targetDisplay", "sorting", "scaler", "raycaster" }, location, out error)) return false;
            string renderMode;
            if (!ReadString(canvas.Get("renderMode"), out renderMode) || (renderMode != "screenSpaceOverlay" && renderMode != "screenSpaceCamera" && renderMode != "worldSpace"))
                return Fail(location + ".renderMode must be screenSpaceOverlay, screenSpaceCamera, or worldSpace.", out error);
            if (canvas.Has("pixelPerfect") && canvas.Get("pixelPerfect").Kind != UIWJsonValue.ValueKind.Boolean)
                return Fail(location + ".pixelPerfect must be true or false.", out error);
            if (canvas.Has("planeDistance") && !UnityFloatValue(canvas.Get("planeDistance"), out _)) return Fail(location + ".planeDistance must be a finite number representable by Unity.", out error);
            if (canvas.Has("targetDisplay") && !IsIntegerAtLeast(canvas.Get("targetDisplay"), 0)) return Fail(location + ".targetDisplay must be a non-negative integer.", out error);
            if (canvas.Has("sorting") && !ValidateSorting(canvas.Get("sorting"), location + ".sorting", out error)) return false;
            UIWJsonValue scaler = canvas.Get("scaler");
            if (scaler == null || scaler.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + ".scaler is required and must be an object.", out error);
            if (!ValidateKeys(scaler, new[] { "mode", "scaleFactor", "referenceResolution", "screenMatchMode", "matchWidthOrHeight", "referencePixelsPerUnit", "physicalUnit", "fallbackScreenDpi", "defaultSpriteDpi", "dynamicPixelsPerUnit" }, location + ".scaler", out error)) return false;
            string scalerMode;
            if (!ReadString(scaler.Get("mode"), out scalerMode) || (scalerMode != "constantPixelSize" && scalerMode != "scaleWithScreenSize" && scalerMode != "constantPhysicalSize"))
                return Fail(location + ".scaler.mode is missing or unsupported.", out error);
            if (scaler.Has("scaleFactor") && !UnityFloatValue(scaler.Get("scaleFactor"), out _)) return Fail(location + ".scaler.scaleFactor must be finite and representable by Unity.", out error);
            if (scaler.Has("referenceResolution") && !ValidatePositiveVector(scaler.Get("referenceResolution"))) return Fail(location + ".scaler.referenceResolution must have positive finite x/y values.", out error);
            if (scaler.Has("screenMatchMode") && !IsStringOneOf(scaler.Get("screenMatchMode"), "matchWidthOrHeight", "expand", "shrink")) return Fail(location + ".scaler.screenMatchMode is unsupported.", out error);
            if (scaler.Has("matchWidthOrHeight") && !IsNumberInRange(scaler.Get("matchWidthOrHeight"), 0, 1)) return Fail(location + ".scaler.matchWidthOrHeight must be between 0 and 1.", out error);
            if (scaler.Has("referencePixelsPerUnit") && !IsPositiveNumber(scaler.Get("referencePixelsPerUnit"))) return Fail(location + ".scaler.referencePixelsPerUnit must be greater than zero.", out error);
            if (scaler.Has("physicalUnit") && !IsStringOneOf(scaler.Get("physicalUnit"), "millimeters", "centimeters", "inches", "points", "picas")) return Fail(location + ".scaler.physicalUnit is unsupported.", out error);
            if (scaler.Has("fallbackScreenDpi") && !IsPositiveNumber(scaler.Get("fallbackScreenDpi"))) return Fail(location + ".scaler.fallbackScreenDpi must be greater than zero.", out error);
            if (scaler.Has("defaultSpriteDpi") && !IsPositiveNumber(scaler.Get("defaultSpriteDpi"))) return Fail(location + ".scaler.defaultSpriteDpi must be greater than zero.", out error);
            if (scaler.Has("dynamicPixelsPerUnit") && !IsPositiveNumber(scaler.Get("dynamicPixelsPerUnit"))) return Fail(location + ".scaler.dynamicPixelsPerUnit must be greater than zero.", out error);
            if (scalerMode == "scaleWithScreenSize" && (!scaler.Has("referenceResolution") || !scaler.Has("screenMatchMode") || !scaler.Has("matchWidthOrHeight")))
                return Fail(location + ".scaler needs referenceResolution, screenMatchMode, and matchWidthOrHeight for scaleWithScreenSize.", out error);
            if (scalerMode == "constantPhysicalSize" && (!scaler.Has("physicalUnit") || !scaler.Has("fallbackScreenDpi") || !scaler.Has("defaultSpriteDpi")))
                return Fail(location + ".scaler needs physicalUnit, fallbackScreenDpi, and defaultSpriteDpi for constantPhysicalSize.", out error);
            UIWJsonValue raycaster = canvas.Get("raycaster");
            if (raycaster == null || raycaster.Kind != UIWJsonValue.ValueKind.Object || raycaster.Get("enabled") == null || raycaster.Get("enabled").Kind != UIWJsonValue.ValueKind.Boolean)
                return Fail(location + ".raycaster.enabled must be specified as true or false.", out error);
            if (!ValidateKeys(raycaster, new[] { "enabled", "ignoreReversedGraphics", "blockingObjects" }, location + ".raycaster", out error)) return false;
            if (raycaster.Has("ignoreReversedGraphics") && raycaster.Get("ignoreReversedGraphics").Kind != UIWJsonValue.ValueKind.Boolean)
                return Fail(location + ".raycaster.ignoreReversedGraphics must be true or false.", out error);
            if (raycaster.Has("blockingObjects") && !IsStringOneOf(raycaster.Get("blockingObjects"), "none", "twoD", "threeD", "all"))
                return Fail(location + ".raycaster.blockingObjects is unsupported.", out error);
            bool needsCamera = renderMode == "screenSpaceCamera" || renderMode == "worldSpace" && raycaster.Get("enabled").Scalar == "true";
            if (needsCamera && !canvas.Has("worldCamera"))
                return Fail(location + ".worldCamera is required for this render mode and raycaster configuration.", out error);
            return true;
        }

        private static bool ValidateSorting(UIWJsonValue sorting, string location, out string error)
        {
            error = null;
            if (sorting == null || sorting.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " must be an object.", out error);
            if (!ValidateKeys(sorting, new[] { "layerName", "order", "overrideSorting" }, location, out error)) return false;
            if (sorting.Has("layerName") && !ReadString(sorting.Get("layerName"), out _)) return Fail(location + ".layerName must be a string.", out error);
            if (sorting.Has("order") && !IsUnityInteger(sorting.Get("order"))) return Fail(location + ".order must be a 32-bit integer.", out error);
            if (sorting.Has("overrideSorting") && sorting.Get("overrideSorting").Kind != UIWJsonValue.ValueKind.Boolean) return Fail(location + ".overrideSorting must be true or false.", out error);
            return true;
        }

        private static bool ValidateKeys(UIWJsonValue value, string[] allowed, string location, out string error)
        {
            error = null;
            if (value == null || value.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " must be an object.", out error);
            for (int i = 0; i < value.Properties.Count; i++)
            {
                bool found = false;
                for (int a = 0; a < allowed.Length; a++)
                    if (string.Equals(value.Properties[i].Name, allowed[a], StringComparison.Ordinal)) { found = true; break; }
                if (!found) return Fail(location + " contains unknown field '" + value.Properties[i].Name + "'. Check its spelling or update the schema.", out error);
            }
            return true;
        }

        private static bool ReadString(UIWJsonValue value, out string result) { result = null; return value != null && value.TryGetString(out result); }
        private static bool StringValue(UIWJsonValue value, string expected) { string actual; return ReadString(value, out actual) && actual == expected; }
        private static bool NumberValue(UIWJsonValue value, out double result) { result = 0; return value != null && value.TryGetNumber(out result) && !double.IsNaN(result) && !double.IsInfinity(result); }
        private static bool UnityFloatValue(UIWJsonValue value, out double result)
        {
            return NumberValue(value, out result) && result >= -float.MaxValue && result <= float.MaxValue;
        }
        private static bool IsUnityInteger(UIWJsonValue value)
        {
            double number;
            return NumberValue(value, out number) && Math.Floor(number) == number && number >= int.MinValue && number <= int.MaxValue;
        }
        private static bool IsIntegerAtLeast(UIWJsonValue value, int minimum)
        {
            double number;
            return NumberValue(value, out number) && Math.Floor(number) == number && number >= minimum && number <= int.MaxValue;
        }
        private static bool IsPositiveNumber(UIWJsonValue value)
        {
            double number;
            return UnityFloatValue(value, out number) && number > 0;
        }
        private static bool IsNumberInRange(UIWJsonValue value, double minimum, double maximum)
        {
            double number;
            return NumberValue(value, out number) && number >= minimum && number <= maximum;
        }
        private static bool ValidatePositiveVector(UIWJsonValue value)
        {
            if (!ValidateVector(value, 2)) return false;
            double x, y;
            return NumberValue(value.Get("x"), out x) && x > 0 && NumberValue(value.Get("y"), out y) && y > 0;
        }
        private static bool IsStringOneOf(UIWJsonValue value, params string[] allowed)
        {
            string text;
            if (!ReadString(value, out text)) return false;
            for (int i = 0; i < allowed.Length; i++)
                if (string.Equals(text, allowed[i], StringComparison.Ordinal)) return true;
            return false;
        }
        private static bool IsSemanticVersion(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string[] parts = value.Split('.');
            if (parts.Length != 3) return false;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length == 0 || (parts[i].Length > 1 && parts[i][0] == '0') || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out _)) return false;
            return true;
        }
        private static bool Fail(string message, out string error) { error = message; return false; }
    }
}
