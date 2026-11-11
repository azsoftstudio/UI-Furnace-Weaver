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
                if (!ValidateComponents(item.Get("components"), ids, location + ".components", out error)) return false;
            }

            if (canvasCount == 0) return Fail("At least one object must define a Canvas.", out error);
            foreach (KeyValuePair<string, string> entry in parents)
            {
                if (entry.Value != null && !objectById.ContainsKey(entry.Value))
                    return Fail("Object '" + entry.Key + "' references missing parent ID '" + entry.Value + "'.", out error);
                var visited = new HashSet<string>(StringComparer.Ordinal);
                string current = entry.Key;
                while (current != null)
                {
                    if (!visited.Add(current)) return Fail("The hierarchy containing object '" + entry.Key + "' has a parent cycle.", out error);
                    current = parents[current];
                }
                UIWJsonValue node = objectById[entry.Key];
                if (node.Get("canvas") != null && entry.Value == null) continue;
                current = entry.Key;
                bool underCanvas = false;
                while (current != null)
                {
                    if (objectById[current].Get("canvas") != null) { underCanvas = true; break; }
                    current = parents[current];
                }
                if (!underCanvas) return Fail("Object '" + entry.Key + "' is not under a Canvas object.", out error);
            }
            return true;
        }

        private static bool ValidateComponents(UIWJsonValue components, HashSet<string> ids, string location, out string error)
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
                if (!ReadString(component.Get("type"), out type) || string.IsNullOrWhiteSpace(type)) return Fail(componentLocation + ".type is required.", out error);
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

        private static bool ValidateRectTransform(UIWJsonValue rect, string location, out string error)
        {
            error = null;
            if (rect == null || rect.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + " is required and must be an object.", out error);
            string mode;
            if (!ReadString(rect.Get("sizeMode"), out mode) || (mode != "sizeDelta" && mode != "offsets"))
                return Fail(location + ".sizeMode must be 'sizeDelta' or 'offsets'.", out error);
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
            if (value == null || value.Kind != UIWJsonValue.ValueKind.Object) return false;
            string[] keys = count == 2 ? new[] { "x", "y" } : new[] { "x", "y", "z" };
            for (int i = 0; i < keys.Length; i++) { double number; if (!NumberValue(value.Get(keys[i]), out number)) return false; }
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
            UIWJsonValue scaler = canvas.Get("scaler");
            if (scaler == null || scaler.Kind != UIWJsonValue.ValueKind.Object) return Fail(location + ".scaler is required and must be an object.", out error);
            if (!ValidateKeys(scaler, new[] { "mode", "scaleFactor", "referenceResolution", "screenMatchMode", "matchWidthOrHeight", "referencePixelsPerUnit", "physicalUnit", "fallbackScreenDpi", "defaultSpriteDpi", "dynamicPixelsPerUnit" }, location + ".scaler", out error)) return false;
            string scalerMode;
            if (!ReadString(scaler.Get("mode"), out scalerMode) || (scalerMode != "constantPixelSize" && scalerMode != "scaleWithScreenSize" && scalerMode != "constantPhysicalSize"))
                return Fail(location + ".scaler.mode is missing or unsupported.", out error);
            UIWJsonValue raycaster = canvas.Get("raycaster");
            if (raycaster == null || raycaster.Kind != UIWJsonValue.ValueKind.Object || raycaster.Get("enabled") == null || raycaster.Get("enabled").Kind != UIWJsonValue.ValueKind.Boolean)
                return Fail(location + ".raycaster.enabled must be specified as true or false.", out error);
            if (!ValidateKeys(raycaster, new[] { "enabled", "ignoreReversedGraphics", "blockingObjects" }, location + ".raycaster", out error)) return false;
            if (renderMode == "screenSpaceCamera" && canvas.Get("worldCamera") == null)
                return Fail(location + ".worldCamera is required for screenSpaceCamera mode.", out error);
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
