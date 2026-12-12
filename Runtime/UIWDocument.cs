using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace AZSoftStudio.UIWeaver
{
    [Serializable]
    public sealed class UIWDocument
    {
        public string format = "uiw";
        public int schemaVersion = 3;
        public string version = "1.0.0";
        public string name;
        public UIWCanvas canvas;
        public List<UIWElement> elements = new List<UIWElement>();
        [NonSerialized] public UIWDocumentV4 schema4;

        public static bool TryParse(string json, out UIWDocument document, out string error)
        {
            document = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "The UIW document is empty. Add a JSON document and try again.";
                return false;
            }

            UIWSchemaProbe probe = null;
            try { probe = JsonUtility.FromJson<UIWSchemaProbe>(json); }
            catch (Exception) { /* The full parser below supplies the useful syntax error. */ }
            if (probe != null && probe.schemaVersion == 4)
            {
                UIWDocumentV4 version4;
                if (!UIWDocumentV4.TryParse(json, out version4, out error)) return false;
                UIWJsonValue rootName = version4.Root.Get("name");
                UIWJsonValue rootVersion = version4.Root.Get("version");
                string parsedName, parsedVersion;
                rootName.TryGetString(out parsedName);
                rootVersion.TryGetString(out parsedVersion);
                document = new UIWDocument { format = "uiw", schemaVersion = 4, version = parsedVersion, name = parsedName, schema4 = version4, canvas = null, elements = new List<UIWElement>() };
                PopulateSchema4Preview(document, version4);
                return true;
            }

            try
            {
                document = JsonUtility.FromJson<UIWDocument>(json);
            }
            catch (Exception exception)
            {
                error = "Could not parse the UIW JSON: " + exception.Message;
                return false;
            }

            if (document == null)
            {
                error = "Could not read the UIW document. Check that the file contains a JSON object.";
                return false;
            }

            if (!document.Validate(out error))
            {
                document = null;
                return false;
            }

            return true;
        }

        // The legacy element list is a display projection only. Schema 4 data remains authoritative
        // in schema4.Root and ToJson always serializes that lossless tree.
        private static void PopulateSchema4Preview(UIWDocument document, UIWDocumentV4 source)
        {
            UIWJsonValue objects = source.Root.Get("objects");
            if (objects == null || objects.Items == null) return;
            UIWJsonValue primaryCanvas = null;
            string primaryCanvasId = null;
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue candidate = objects.Items[i];
                if (candidate == null || !candidate.Has("canvas")) continue;
                primaryCanvas = candidate;
                UIWJsonValue id = candidate.Get("id");
                primaryCanvasId = id == null ? null : id.Scalar;
                break;
            }
            if (primaryCanvas == null) return;
            document.canvas = new UIWCanvas { id = primaryCanvasId, name = ReadPreviewString(primaryCanvas.Get("name")) };
            document.elements = new List<UIWElement>(Math.Max(0, objects.Items.Count - 1));
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue item = objects.Items[i];
                if (ReferenceEquals(item, primaryCanvas)) continue;
                UIWJsonValue parent = item.Get("parentId");
                string parentId = parent == null || parent.Kind == UIWJsonValue.ValueKind.Null ? null : parent.Scalar;
                // The existing tree view has one root row. Keep other root Canvases visible beneath
                // the primary root for now; their actual parent relation remains unchanged in Root.
                if (parentId == null) parentId = primaryCanvasId;
                var preview = new UIWElement
                {
                    id = ReadPreviewString(item.Get("id")),
                    parentId = parentId,
                    type = "Node",
                    name = ReadPreviewString(item.Get("name")),
                    buildGroup = ReadPreviewString(item.Get("buildGroup")),
                    active = item.Get("active") != null && item.Get("active").Scalar == "true"
                };
                UIWJsonValue rect = item.Get("rectTransform");
                if (rect != null)
                {
                    UIWJsonValue position = rect.Get("anchoredPosition3D");
                    preview.positionX = ReadPreviewFloat(position == null ? null : position.Get("x"));
                    preview.positionY = ReadPreviewFloat(position == null ? null : position.Get("y"));
                    UIWJsonValue size = rect.Get("sizeDelta");
                    if (size != null)
                    {
                        preview.width = ReadPreviewFloat(size.Get("x"));
                        preview.height = ReadPreviewFloat(size.Get("y"));
                    }
                }
                document.elements.Add(preview);
            }
        }

        private static string ReadPreviewString(UIWJsonValue value)
        {
            string result;
            return value != null && value.TryGetString(out result) ? result : null;
        }

        private static float ReadPreviewFloat(UIWJsonValue value)
        {
            double result;
            return value != null && value.TryGetNumber(out result) && result >= -float.MaxValue && result <= float.MaxValue
                ? (float)result : 0f;
        }

        public string ToJson(bool prettyPrint = true)
        {
            if (schemaVersion == 4 && schema4 != null) return schema4.ToJson(prettyPrint);
            return JsonUtility.ToJson(this, prettyPrint);
        }

        public bool Validate(out string error)
        {
            error = null;
            if (schemaVersion == 4)
            {
                if (schema4 == null) return Fail("Schema 4 document data is missing. Parse the source JSON again.", out error);
                return schema4.Validate(out error);
            }
            if (format != "uiw")
                return Fail("Unsupported document format. Expected \"uiw\".", out error);

            if (schemaVersion < 1 || schemaVersion > 3)
                return Fail("Unsupported UIW schemaVersion '" + schemaVersion + "'. This parser supports schemaVersion 1–4; use schemaVersion 1–3 with the current scene builder.", out error);

            if (!IsSemanticVersion(version))
                return Fail("Document version must use MAJOR.MINOR.PATCH, for example 1.0.0.", out error);

            if (canvas == null || string.IsNullOrWhiteSpace(canvas.id))
                return Fail("Canvas is missing an id. Add a stable canvas.id (a GUID is recommended).", out error);

            if (canvas.referenceWidth <= 0 || canvas.referenceHeight <= 0)
                return Fail("Canvas referenceWidth and referenceHeight must be greater than zero.", out error);

            if (elements == null || elements.Count == 0)
                return Fail("The document has no elements. Add at least one UI element.", out error);

            var elementsById = new Dictionary<string, UIWElement>(StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal) { canvas.id };

            for (int i = 0; i < elements.Count; i++)
            {
                UIWElement element = elements[i];
                if (element == null)
                    return Fail("Element at index " + i + " is null. Remove it or replace it with a valid element.", out error);
                if (string.IsNullOrWhiteSpace(element.id))
                    return Fail("Element at index " + i + " has no id. Assign a stable unique id (a GUID is recommended).", out error);
                if (!string.IsNullOrEmpty(element.buildGroup))
                {
                    if (element.buildGroup.Length > 128)
                        return Fail("Element '" + element.id + "' has a buildGroup longer than 128 characters. Shorten the review group name.", out error);
                    for (int c = 0; c < element.buildGroup.Length; c++)
                        if (char.IsControl(element.buildGroup[c]))
                            return Fail("Element '" + element.id + "' has a buildGroup containing a control character. Use a readable group name.", out error);
                }
                if (!ids.Add(element.id))
                    return Fail("Duplicate element id '" + element.id + "'. Every canvas and UI element must have a unique stable id.", out error);
                elementsById.Add(element.id, element);
                if (element.type != "Text" && element.type != "Button" && element.type != "Image" && element.type != "Node")
                    return Fail("Element '" + element.id + "' has unsupported type '" + (element.type ?? "<missing>") + "'. Use Text, Button, Image, or Node.", out error);
                if (element.type == "Node" && schemaVersion < 3)
                    return Fail("Generic Node elements require UIW schemaVersion 3.", out error);
                if (element.type == "Image" && string.IsNullOrWhiteSpace(element.spritePath))
                    return Fail("Image '" + element.id + "' has no spritePath. Set it to a Sprite asset path.", out error);
                if (element.type == "Image" && schemaVersion < 2)
                    return Fail("Image elements require UIW schemaVersion 2 or later. Update the document schemaVersion.", out error);
                bool rendersText = element.type == "Text" || (element.type == "Button" && !string.IsNullOrWhiteSpace(element.text));
                if (rendersText && element.fontSize <= 0)
                    return Fail("Element '" + element.id + "' renders text and therefore needs a fontSize greater than zero.", out error);
                if (!IsFinite(element.positionX) || !IsFinite(element.positionY) || !IsFinite(element.width) || !IsFinite(element.height) || element.width < 0 || element.height < 0)
                    return Fail("Element '" + element.id + "' has invalid layout values. Position and size must be finite, and width and height cannot be negative.", out error);
                if (!IsColor(element.color))
                    return Fail("Element '" + element.id + "' color must contain four finite values.", out error);
                if (schemaVersion < 3 && element.components != null && element.components.Count > 0)
                    return Fail("Element '" + element.id + "' uses the components list, which requires UIW schemaVersion 3.", out error);
                var componentNames = new HashSet<string>(StringComparer.Ordinal);
                if (!ValidateComponents(element, element.scripts, componentNames, "scripts", out error) ||
                    !ValidateComponents(element, element.components, componentNames, "components", out error)) return false;
            }

            for (int i = 0; i < elements.Count; i++)
            {
                string parentId = elements[i].parentId;
                if (!string.IsNullOrEmpty(parentId) && !ids.Contains(parentId))
                    return Fail("Element '" + elements[i].id + "' references missing parent id '" + parentId + "'.", out error);
                if (parentId == elements[i].id)
                    return Fail("Element '" + elements[i].id + "' cannot be its own parent.", out error);
            }

            var visitState = new Dictionary<string, byte>(elements.Count, StringComparer.Ordinal);
            var path = new List<UIWElement>();
            for (int i = 0; i < elements.Count; i++)
            {
                UIWElement current = elements[i];
                path.Clear();
                while (current != null)
                {
                    byte state;
                    if (visitState.TryGetValue(current.id, out state))
                    {
                        if (state == 1)
                            return Fail("The hierarchy containing element '" + elements[i].id + "' has a parent cycle.", out error);
                        break;
                    }
                    visitState.Add(current.id, 1);
                    path.Add(current);
                    if (string.IsNullOrEmpty(current.parentId)) break;
                    if (current.parentId == canvas.id) break;
                    current = elementsById[current.parentId];
                }
                for (int p = 0; p < path.Count; p++)
                    visitState[path[p].id] = 2;
            }

            return true;
        }

        private static bool IsSemanticVersion(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string[] parts = value.Split('.');
            if (parts.Length != 3) return false;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length == 0 || (parts[i].Length > 1 && parts[i][0] == '0') ||
                    !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out _)) return false;
            return true;
        }

        private static bool IsSupportedScriptFieldKind(string value)
        {
            return value == "string" || value == "bool" || value == "int" || value == "float" ||
                   value == "long" || value == "double" || value == "enum" || value == "vector2" ||
                   value == "vector3" || value == "vector4" || value == "vector2Int" || value == "vector3Int" ||
                   value == "rect" || value == "rectInt" || value == "quaternion" || value == "bounds" ||
                   value == "boundsInt" || value == "layerMask" || value == "color" || value == "asset" ||
                   value == "scene" || value == "arraySize" || value == "element" || value == "component";
        }

        private static bool ValidateComponents(UIWElement element, List<UIWComponentConfig> components, HashSet<string> names, string listName, out string error)
        {
            error = null;
            if (components == null) return true;
            for (int i = 0; i < components.Count; i++)
            {
                UIWComponentConfig component = components[i];
                if (component == null || string.IsNullOrWhiteSpace(component.className))
                    return Fail("Element '" + element.id + "' has a " + listName + " entry without a className.", out error);
                if (!names.Add(component.className))
                    return Fail("Element '" + element.id + "' lists component '" + component.className + "' more than once.", out error);
                var propertyNames = new HashSet<string>(StringComparer.Ordinal);
                if (component.fields == null) continue;
                for (int p = 0; p < component.fields.Count; p++)
                {
                    UIWScriptField field = component.fields[p];
                    if (field == null || string.IsNullOrWhiteSpace(field.property))
                        return Fail("Component '" + component.className + "' on element '" + element.id + "' has a field without a property path.", out error);
                    if (!propertyNames.Add(field.property))
                        return Fail("Component '" + component.className + "' configures property '" + field.property + "' more than once.", out error);
                    if (!IsSupportedScriptFieldKind(field.kind))
                        return Fail("Component field '" + field.property + "' uses unsupported kind '" + (field.kind ?? "<missing>") + "'.", out error);
                    if (field.value == null)
                        return Fail("Component field '" + field.property + "' has no value.", out error);
                    if ((field.kind == "element" || field.kind == "component") && string.IsNullOrWhiteSpace(field.value))
                        return Fail("Component reference field '" + field.property + "' has no target id or component type.", out error);
                }
            }
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsColor(float[] value)
        {
            if (value == null || value.Length != 4) return false;
            for (int i = 0; i < value.Length; i++)
                if (!IsFinite(value[i])) return false;
            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        public static string GenerateStableId()
        {
            return Guid.NewGuid().ToString("N");
        }
    }

    [Serializable]
    internal sealed class UIWSchemaProbe { public int schemaVersion; }

    [Serializable]
    public sealed class UIWCanvas
    {
        public string id;
        [NonSerialized] public string name;
        public int referenceWidth = 1920;
        public int referenceHeight = 1080;
    }

    [Serializable]
    public sealed class UIWElement
    {
        public string id;
        public string parentId;
        public string type;
        public string name;
        // Optional build-review label only; the UGUI builder does not create a GameObject for this value.
        public string buildGroup;
        [NonSerialized] public bool active = true;
        public string text;
        public int fontSize = 32;
        public float positionX;
        public float positionY;
        public float width = 300;
        public float height = 80;
        public float[] color = { 1f, 1f, 1f, 1f };
        public string spritePath;
        public List<UIWComponentConfig> scripts = new List<UIWComponentConfig>();
        public List<UIWComponentConfig> components = new List<UIWComponentConfig>();
    }

    [Serializable]
    public sealed class UIWComponentConfig
    {
        public string className;
        public List<UIWScriptField> fields = new List<UIWScriptField>();
    }

    [Serializable]
    public sealed class UIWScriptField
    {
        public string property;
        public string kind;
        public string value;
        public string targetComponent;
    }

}
