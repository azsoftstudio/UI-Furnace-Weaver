using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ReflectionAssembly = System.Reflection.Assembly;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UGUI = UnityEngine.UI;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal static class UIWScriptBinder
    {
        private sealed class PreparedField
        {
            public UIWScriptField Source;
            public object Value;
            public string ReferenceElementId;
            public Type ReferenceComponentType;
        }

        private sealed class PreparedScript
        {
            public Type Type;
            public List<PreparedField> Fields;
        }

        private static readonly Dictionary<string, Type> TypeCache = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly Dictionary<Type, Dictionary<string, Type>> SerializedFieldTypeCache = new Dictionary<Type, Dictionary<string, Type>>();
        private static Dictionary<string, List<Type>> typeIndex;
        private static string typeIndexScanWarning;
        private static HashSet<string> playerAssemblyNames;

        public static bool TryPrepare(UIWDocument document, out Dictionary<string, List<object>> preparedByElement, out string error)
        {
            preparedByElement = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            var elementsById = new Dictionary<string, UIWElement>(document.elements.Count, StringComparer.Ordinal);
            for (int i = 0; i < document.elements.Count; i++) elementsById.Add(document.elements[i].id, document.elements[i]);
            error = null;

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                int scriptCount = element.scripts == null ? 0 : element.scripts.Count;
                int componentCount = element.components == null ? 0 : element.components.Count;
                if (scriptCount + componentCount == 0) continue;

                var preparedScripts = new List<object>(scriptCount + componentCount);
                var resolvedTypes = new HashSet<Type>();
                for (int s = 0; s < scriptCount; s++)
                {
                    UIWComponentConfig script = element.scripts[s];
                    if (!TryPrepareComponent(document, elementsById, element, script.className, script.fields, resolvedTypes, preparedScripts, out error)) return false;
                }
                for (int c = 0; c < componentCount; c++)
                {
                    UIWComponentConfig component = element.components[c];
                    if (!TryPrepareComponent(document, elementsById, element, component.className, component.fields, resolvedTypes, preparedScripts, out error)) return false;
                }
                preparedByElement.Add(element.id, preparedScripts);
            }

            return ValidateElementReferences(document, elementsById, preparedByElement, out error);
        }

        private static bool TryPrepareComponent(UIWDocument document, Dictionary<string, UIWElement> elementsById, UIWElement element, string className, List<UIWScriptField> settings,
            HashSet<Type> resolvedTypes, List<object> preparedComponents, out string error)
        {
            Type componentType;
            if (!TryResolveScriptType(className, out componentType, out error))
            {
                string detail = error;
                return PrefixError(element, className, detail, out error);
            }

            if (!typeof(Component).IsAssignableFrom(componentType) || componentType == typeof(Transform) ||
                componentType == typeof(RectTransform) || componentType.IsAbstract || componentType.ContainsGenericParameters)
                return PrefixError(element, className, "the named type must be a concrete Component (Transform is provided by every UIW element).", out error);
            if (IsEditorOnlyAssembly(componentType.Assembly))
                return PrefixError(element, className, "the component is in an Editor-only assembly and cannot be included in a game scene.", out error);
            if (!resolvedTypes.Add(componentType))
                return PrefixError(element, className, "the same component type is configured more than once on this element.", out error);

            var seenProperties = new HashSet<string>(StringComparer.Ordinal);
            var fields = new List<PreparedField>(settings == null ? 0 : settings.Count);
            int arraySizeFieldCount = 0;
            if (settings != null)
            {
                for (int f = 0; f < settings.Count; f++)
                {
                    UIWScriptField setting = settings[f];
                    if (!seenProperties.Add(setting.property))
                        return PrefixError(element, className, "property '" + setting.property + "' is configured more than once.", out error);
                    Type fieldType;
                    if (!TryGetSerializedFieldCached(componentType, setting.property, out fieldType, out error))
                    {
                        string detail = error;
                        return PrefixError(element, className, detail, out error);
                    }
                    var preparedField = new PreparedField { Source = setting };
                    if (setting.kind == "element" || setting.kind == "component")
                    {
                        if (!TryPrepareObjectReference(elementsById, element, setting, fieldType, preparedField, out error))
                        {
                            string detail = error;
                            return PrefixError(element, className, detail, out error);
                        }
                    }
                    else
                    {
                        object parsedValue;
                        if (!TryParseValue(setting, fieldType, out parsedValue, out error))
                        {
                            string detail = error;
                            return PrefixError(element, className, detail, out error);
                        }
                        preparedField.Value = parsedValue;
                    }
                    if (setting.kind == "arraySize") fields.Insert(arraySizeFieldCount++, preparedField);
                    else fields.Add(preparedField);
                }
            }
            preparedComponents.Add(new PreparedScript { Type = componentType, Fields = fields });
            error = null;
            return true;
        }

        private static bool TryPrepareObjectReference(Dictionary<string, UIWElement> elementsById, UIWElement sourceElement,
            UIWScriptField setting, Type fieldType, PreparedField prepared, out string error)
        {
            error = null;
            string targetId = setting.kind == "component" ? sourceElement.id : setting.value;
            if (!elementsById.ContainsKey(targetId))
            {
                error = "target element id '" + targetId + "' does not exist in this document.";
                return false;
            }

            Type targetType = null;
            if (setting.kind == "component")
            {
                if (!TryResolveScriptType(setting.value, out targetType, out error)) return false;
                if (!typeof(Component).IsAssignableFrom(targetType))
                {
                    error = "component reference type '" + setting.value + "' is not a Unity Component.";
                    return false;
                }
                if (targetType.IsAbstract || targetType.ContainsGenericParameters || IsEditorOnlyAssembly(targetType.Assembly))
                {
                    error = "component reference type '" + setting.value + "' must be concrete and available in a runtime assembly.";
                    return false;
                }
            }
            else if (!string.IsNullOrWhiteSpace(setting.targetComponent))
            {
                if (!TryResolveScriptType(setting.targetComponent, out targetType, out error)) return false;
                if (!typeof(Component).IsAssignableFrom(targetType))
                {
                    error = "targetComponent '" + setting.targetComponent + "' is not a Unity Component.";
                    return false;
                }
                if (targetType.IsAbstract || targetType.ContainsGenericParameters || IsEditorOnlyAssembly(targetType.Assembly))
                {
                    error = "targetComponent '" + setting.targetComponent + "' must be concrete and available in a runtime assembly.";
                    return false;
                }
            }
            else if (fieldType == typeof(GameObject))
            {
                targetType = null;
            }
            else if (typeof(Component).IsAssignableFrom(fieldType) && !fieldType.IsAbstract && fieldType != typeof(Component))
            {
                targetType = fieldType;
            }
            else
            {
                error = "specify targetComponent when referencing a field typed as an abstract Component or UnityEngine.Object.";
                return false;
            }

            if (targetType != null && !fieldType.IsAssignableFrom(targetType))
            {
                error = "referenced component type " + targetType.FullName + " is not assignable to field type " + fieldType.FullName + ".";
                return false;
            }
            prepared.ReferenceElementId = targetId;
            prepared.ReferenceComponentType = targetType;
            return true;
        }

        private static bool ValidateElementReferences(UIWDocument document, Dictionary<string, UIWElement> elementsById,
            Dictionary<string, List<object>> preparedByElement, out string error)
        {
            error = null;
            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement source = document.elements[i];
                List<object> prepared;
                if (!preparedByElement.TryGetValue(source.id, out prepared)) continue;
                for (int c = 0; c < prepared.Count; c++)
                {
                    PreparedScript component = (PreparedScript)prepared[c];
                    for (int f = 0; f < component.Fields.Count; f++)
                    {
                        PreparedField field = component.Fields[f];
                        if (field.ReferenceElementId == null || field.ReferenceComponentType == null) continue;
                        UIWElement target;
                        if (!elementsById.TryGetValue(field.ReferenceElementId, out target) || !ProvidesComponent(target, preparedByElement, field.ReferenceComponentType))
                        {
                            error = "Element '" + source.id + "' references component '" + field.ReferenceComponentType.FullName + "' on element '" + field.ReferenceElementId + "', but that component is not generated there.";
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        private static bool ProvidesComponent(UIWElement target, Dictionary<string, List<object>> preparedByElement, Type requestedType)
        {
            if (requestedType.IsAssignableFrom(typeof(RectTransform))) return true;
            if (target.type == "Text" && requestedType.IsAssignableFrom(typeof(UGUI.Text))) return true;
            if (target.type == "Image" && requestedType.IsAssignableFrom(typeof(UGUI.Image))) return true;
            if (target.type == "Button" && (requestedType.IsAssignableFrom(typeof(UGUI.Button)) || requestedType.IsAssignableFrom(typeof(UGUI.Image)))) return true;
            List<object> prepared;
            if (!preparedByElement.TryGetValue(target.id, out prepared)) return false;
            for (int i = 0; i < prepared.Count; i++)
                if (requestedType.IsAssignableFrom(((PreparedScript)prepared[i]).Type)) return true;
            return false;
        }

        public static void Apply(GameObject target, List<object> preparedScripts, Dictionary<string, GameObject> elementsById)
        {
            AddComponents(target, preparedScripts);
            ApplyFields(target, preparedScripts, elementsById);
        }

        public static void AddComponents(GameObject target, List<object> preparedScripts)
        {
            for (int i = 0; i < preparedScripts.Count; i++)
            {
                PreparedScript script = (PreparedScript)preparedScripts[i];
                if (target.GetComponent(script.Type) == null)
                    Undo.AddComponent(target, script.Type);
            }
        }

        public static void ApplyFields(GameObject target, List<object> preparedScripts, Dictionary<string, GameObject> elementsById)
        {
            for (int i = 0; i < preparedScripts.Count; i++)
            {
                PreparedScript script = (PreparedScript)preparedScripts[i];
                Component component = target.GetComponent(script.Type);
                Undo.RecordObject(component, "Configure UIWeaver Script");
                var serializedObject = new SerializedObject(component);
                for (int f = 0; f < script.Fields.Count; f++)
                {
                    PreparedField field = script.Fields[f];
                    SerializedProperty property = serializedObject.FindProperty(field.Source.property);
                    if (property == null)
                        throw new InvalidOperationException("Could not find serialized property '" + field.Source.property + "' on " + script.Type.FullName + ".");
                    if (field.ReferenceElementId != null)
                    {
                        GameObject referencedObject = elementsById[field.ReferenceElementId];
                        UnityEngine.Object reference = field.ReferenceComponentType == null
                            ? (UnityEngine.Object)referencedObject
                            : referencedObject.GetComponent(field.ReferenceComponentType);
                        if (reference == null)
                            throw new InvalidOperationException("Could not resolve component reference '" + field.Source.value + "' for property '" + field.Source.property + "'.");
                        property.objectReferenceValue = reference;
                        continue;
                    }
                    SetProperty(property, field.Source.kind, field.Value);
                    if (field.Source.kind == "arraySize")
                    {
                        serializedObject.ApplyModifiedProperties();
                        serializedObject.Update();
                    }
                }
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(component);
            }
        }

        private static bool TryResolveScriptType(string className, out Type resolved, out string error)
        {
            error = null;
            if (TypeCache.TryGetValue(className, out resolved)) return true;

            resolved = Type.GetType(className, false);
            if (resolved != null)
            {
                TypeCache[className] = resolved;
                return true;
            }

            if (typeIndex == null)
                BuildTypeIndex();

            List<Type> matches;
            if (!typeIndex.TryGetValue(className, out matches) || matches.Count == 0)
            {
                resolved = null;
                error = "component '" + className + "' was not found. Compile it in a runtime assembly, then use its namespace-qualified class name." +
                    (string.IsNullOrEmpty(typeIndexScanWarning) ? string.Empty : " " + typeIndexScanWarning);
                return false;
            }
            if (matches.Count != 1)
            {
                resolved = null;
                error = "component type '" + className + "' is ambiguous; use its assembly-qualified type name (namespace and assembly).";
                return false;
            }
            resolved = matches[0];
            TypeCache[className] = resolved;
            return true;
        }

        public static bool TryGetRequiredComponentTypes(string className, out List<Type> requiredTypes, out string error)
        {
            requiredTypes = new List<Type>();
            Type componentType;
            if (!TryResolveScriptType(className, out componentType, out error)) return false;
            if (!typeof(Component).IsAssignableFrom(componentType))
            {
                error = "type '" + className + "' is not a Unity Component.";
                return false;
            }

            var found = new HashSet<Type>();
            for (Type current = componentType; current != null && typeof(Component).IsAssignableFrom(current); current = current.BaseType)
            {
                IList<CustomAttributeData> attributes = CustomAttributeData.GetCustomAttributes(current);
                for (int i = 0; i < attributes.Count; i++)
                {
                    CustomAttributeData attribute = attributes[i];
                    if (attribute.AttributeType != typeof(RequireComponent)) continue;
                    for (int a = 0; a < attribute.ConstructorArguments.Count; a++)
                    {
                        Type required = attribute.ConstructorArguments[a].Value as Type;
                        if (required != null && typeof(Component).IsAssignableFrom(required) && found.Add(required))
                            requiredTypes.Add(required);
                    }
                }
            }
            error = null;
            return true;
        }

        public static bool TryResolveComponentType(string className, out Type componentType, out string error)
        {
            return TryResolveScriptType(className, out componentType, out error);
        }

        private static void BuildTypeIndex()
        {
            typeIndex = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
            typeIndexScanWarning = null;
            ReflectionAssembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type[] types;
                try
                {
                    types = assemblies[i].GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types;
                    if (string.IsNullOrEmpty(typeIndexScanWarning))
                    {
                        string assemblyName;
                        try { assemblyName = assemblies[i].GetName().Name; }
                        catch (Exception) { assemblyName = "an assembly"; }
                        typeIndexScanWarning = "Some types could not be loaded from assembly '" + assemblyName + "'.";
                    }
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    if (string.IsNullOrEmpty(typeIndexScanWarning))
                    {
                        string assemblyName;
                        try { assemblyName = assemblies[i].GetName().Name; }
                        catch (Exception) { assemblyName = "an assembly"; }
                        typeIndexScanWarning = "Some project assemblies could not be scanned (" + assemblyName + ": " + exception.GetType().Name + ").";
                    }
                    continue;
                }

                if (types == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Type candidate = types[t];
                    if (candidate == null || !candidate.IsClass || !typeof(Component).IsAssignableFrom(candidate)) continue;
                    AddTypeIndexEntry(candidate.Name, candidate);
                    if (!string.IsNullOrEmpty(candidate.FullName) && candidate.FullName != candidate.Name)
                        AddTypeIndexEntry(candidate.FullName, candidate);
                }
            }
        }

        internal static bool IsEditorOnlyAssembly(ReflectionAssembly assembly)
        {
            string assemblyName = assembly.GetName().Name;
            if (assemblyName.StartsWith("UnityEditor", StringComparison.Ordinal)) return true;
            if (assemblyName.StartsWith("UnityEngine", StringComparison.Ordinal)) return false;
            if (playerAssemblyNames == null)
            {
                playerAssemblyNames = new HashSet<string>(StringComparer.Ordinal);
                UnityEditor.Compilation.Assembly[] playerAssemblies = CompilationPipeline.GetAssemblies(AssembliesType.Player);
                for (int i = 0; i < playerAssemblies.Length; i++)
                    playerAssemblyNames.Add(playerAssemblies[i].name);
            }
            return !playerAssemblyNames.Contains(assemblyName);
        }

        private static void AddTypeIndexEntry(string name, Type type)
        {
            List<Type> candidates;
            if (!typeIndex.TryGetValue(name, out candidates))
            {
                candidates = new List<Type>(1);
                typeIndex.Add(name, candidates);
            }
            if (!candidates.Contains(type)) candidates.Add(type);
        }

        private static bool TryGetSerializedField(Type rootType, string propertyPath, out Type finalType, out string error)
        {
            finalType = null;
            error = null;
            string[] segments = propertyPath.Split('.');
            Type currentType = rootType;
            bool expectArrayData = false;
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == "Array")
                {
                    if (!TryGetCollectionElementType(currentType, out _))
                    {
                        error = "field path '" + propertyPath + "' uses Array on a non-array field.";
                        return false;
                    }
                    expectArrayData = true;
                    continue;
                }
                if (expectArrayData)
                {
                    if (segments[i] == "size" && i == segments.Length - 1)
                    {
                        finalType = typeof(int);
                        return true;
                    }
                    int elementIndex;
                    if (!TryParseArrayDataSegment(segments[i], out elementIndex) || elementIndex < 0)
                    {
                        error = "field path '" + propertyPath + "' must use Array.data[index] for collection entries.";
                        return false;
                    }
                    Type elementType;
                    if (!TryGetCollectionElementType(currentType, out elementType))
                    {
                        error = "field path '" + propertyPath + "' indexes a non-array field.";
                        return false;
                    }
                    currentType = elementType;
                    finalType = currentType;
                    expectArrayData = false;
                    continue;
                }

                FieldInfo field = null;
                for (Type declaringType = currentType; declaringType != null && field == null; declaringType = declaringType.BaseType)
                    field = declaringType.GetField(segments[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null)
                {
                    error = "serialized field path '" + propertyPath + "' does not exist.";
                    return false;
                }
                if (field.IsStatic || field.IsInitOnly || field.IsNotSerialized || (!field.IsPublic && !Attribute.IsDefined(field, typeof(SerializeField))))
                {
                    error = "field path '" + propertyPath + "' contains a field Unity does not serialize. Use a public field or [SerializeField].";
                    return false;
                }
                Type ignoredElementType;
                bool isCollection = TryGetCollectionElementType(field.FieldType, out ignoredElementType);
                if (i < segments.Length - 1 && !Attribute.IsDefined(field.FieldType, typeof(SerializableAttribute)) && !isCollection)
                {
                    error = "nested field path '" + propertyPath + "' must pass through a [Serializable] class or struct.";
                    return false;
                }
                currentType = field.FieldType;
                finalType = currentType;
            }
            return true;
        }

        internal static bool TryGetSerializedFieldCached(Type rootType, string propertyPath, out Type finalType, out string error)
        {
            Dictionary<string, Type> fields;
            if (SerializedFieldTypeCache.TryGetValue(rootType, out fields) && fields.TryGetValue(propertyPath, out finalType))
            {
                error = null;
                return true;
            }

            if (!TryGetSerializedField(rootType, propertyPath, out finalType, out error)) return false;
            if (fields == null)
            {
                fields = new Dictionary<string, Type>(StringComparer.Ordinal);
                SerializedFieldTypeCache.Add(rootType, fields);
            }
            fields[propertyPath] = finalType;
            return true;
        }

        private static bool TryGetCollectionElementType(Type collectionType, out Type elementType)
        {
            if (collectionType.IsArray)
            {
                elementType = collectionType.GetElementType();
                return true;
            }
            if (collectionType.IsGenericType && collectionType.GetGenericTypeDefinition() == typeof(List<>))
            {
                elementType = collectionType.GetGenericArguments()[0];
                return true;
            }
            elementType = null;
            return false;
        }

        private static bool TryParseArrayDataSegment(string segment, out int index)
        {
            index = -1;
            if (!segment.StartsWith("data[", StringComparison.Ordinal) || !segment.EndsWith("]", StringComparison.Ordinal)) return false;
            return int.TryParse(segment.Substring(5, segment.Length - 6), NumberStyles.None, CultureInfo.InvariantCulture, out index);
        }

        private static bool TryParseValue(UIWScriptField setting, Type fieldType, out object value, out string error)
        {
            value = null;
            error = null;
            string raw = setting.value;
            switch (setting.kind)
            {
                case "string":
                    if (fieldType != typeof(string)) return TypeMismatch(setting, fieldType, out error);
                    value = raw;
                    return true;
                case "scene":
                    if (fieldType != typeof(string) && fieldType != typeof(UIWSceneReference)) return TypeMismatch(setting, fieldType, out error);
                    return TryResolveScenePath(raw, fieldType == typeof(string), out value, out error);
                case "bool":
                    bool boolValue;
                    if (fieldType != typeof(bool)) return TypeMismatch(setting, fieldType, out error);
                    if (!bool.TryParse(raw, out boolValue)) { error = "field '" + setting.property + "' must be 'true' or 'false'."; return false; }
                    value = boolValue;
                    return true;
                case "int":
                    int intValue;
                    if (fieldType != typeof(int)) return TypeMismatch(setting, fieldType, out error);
                    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue)) { error = "field '" + setting.property + "' must be a 32-bit integer."; return false; }
                    value = intValue;
                    return true;
                case "float":
                    float floatValue;
                    if (fieldType != typeof(float)) return TypeMismatch(setting, fieldType, out error);
                    if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out floatValue) || float.IsNaN(floatValue) || float.IsInfinity(floatValue))
                    { error = "field '" + setting.property + "' must be a finite number."; return false; }
                    value = floatValue;
                    return true;
                case "double":
                    double doubleValue;
                    if (fieldType != typeof(double)) return TypeMismatch(setting, fieldType, out error);
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out doubleValue) || double.IsNaN(doubleValue) || double.IsInfinity(doubleValue))
                    { error = "field '" + setting.property + "' must be a finite number."; return false; }
                    value = doubleValue;
                    return true;
                case "long":
                    long longValue;
                    if (fieldType != typeof(long)) return TypeMismatch(setting, fieldType, out error);
                    if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out longValue))
                    { error = "field '" + setting.property + "' must be a 64-bit integer."; return false; }
                    value = longValue;
                    return true;
                case "arraySize":
                    int arraySize;
                    if (fieldType != typeof(int)) return TypeMismatch(setting, fieldType, out error);
                    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out arraySize) || arraySize < 0)
                    { error = "field '" + setting.property + "' must be a non-negative array size."; return false; }
                    value = arraySize;
                    return true;
                case "layerMask":
                    int layerMaskValue;
                    if (fieldType != typeof(LayerMask)) return TypeMismatch(setting, fieldType, out error);
                    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out layerMaskValue))
                    { error = "field '" + setting.property + "' must be a layer mask integer."; return false; }
                    value = (LayerMask)layerMaskValue;
                    return true;
                case "enum":
                    if (!fieldType.IsEnum) return TypeMismatch(setting, fieldType, out error);
                    try
                    {
                        object enumValue = Enum.Parse(fieldType, raw, false);
                        if (!Enum.IsDefined(fieldType, enumValue)) throw new ArgumentException();
                        value = enumValue;
                        return true;
                    }
                    catch (ArgumentException) { error = "value '" + raw + "' is not a member of enum " + fieldType.FullName + "."; return false; }
                case "vector2": return TryParseVector(setting, fieldType, 2, out value, out error);
                case "vector3": return TryParseVector(setting, fieldType, 3, out value, out error);
                case "vector4": return TryParseVector(setting, fieldType, 4, out value, out error);
                case "vector2Int": return TryParseVector(setting, fieldType, 2, out value, out error);
                case "vector3Int": return TryParseVector(setting, fieldType, 3, out value, out error);
                case "rect": return TryParseVector(setting, fieldType, 4, out value, out error);
                case "rectInt": return TryParseVector(setting, fieldType, 4, out value, out error);
                case "quaternion": return TryParseVector(setting, fieldType, 4, out value, out error);
                case "bounds": return TryParseVector(setting, fieldType, 6, out value, out error);
                case "boundsInt": return TryParseVector(setting, fieldType, 6, out value, out error);
                case "color": return TryParseVector(setting, fieldType, 4, out value, out error);
                case "asset":
                    if (!typeof(UnityEngine.Object).IsAssignableFrom(fieldType)) return TypeMismatch(setting, fieldType, out error);
                    UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath(raw, fieldType);
                    if (asset == null) { error = "asset path '" + raw + "' could not be loaded as " + fieldType.Name + "."; return false; }
                    value = asset;
                    return true;
                default:
                    error = "unsupported field kind '" + setting.kind + "'.";
                    return false;
            }
        }

        private static bool TryParseVector(UIWScriptField setting, Type fieldType, int count, out object value, out string error)
        {
            value = null;
            error = null;
            string[] parts = setting.value.Split(',');
            if (parts.Length != count)
            {
                error = "field '" + setting.property + "' expects " + count + " comma-separated numbers.";
                return false;
            }
            bool integerKind = setting.kind == "vector2Int" || setting.kind == "vector3Int" || setting.kind == "rectInt" || setting.kind == "boundsInt";
            if (integerKind)
            {
                int[] integers = new int[count];
                for (int i = 0; i < count; i++)
                    if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out integers[i]))
                    {
                        error = "field '" + setting.property + "' contains an invalid integer.";
                        return false;
                    }
                switch (setting.kind)
                {
                    case "vector2Int": if (fieldType != typeof(Vector2Int)) return TypeMismatch(setting, fieldType, out error); value = new Vector2Int(integers[0], integers[1]); return true;
                    case "vector3Int": if (fieldType != typeof(Vector3Int)) return TypeMismatch(setting, fieldType, out error); value = new Vector3Int(integers[0], integers[1], integers[2]); return true;
                    case "rectInt": if (fieldType != typeof(RectInt)) return TypeMismatch(setting, fieldType, out error); value = new RectInt(integers[0], integers[1], integers[2], integers[3]); return true;
                    case "boundsInt": if (fieldType != typeof(BoundsInt)) return TypeMismatch(setting, fieldType, out error); value = new BoundsInt(integers[0], integers[1], integers[2], integers[3], integers[4], integers[5]); return true;
                }
            }
            float[] numbers = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]) || float.IsNaN(numbers[i]) || float.IsInfinity(numbers[i]))
                {
                    error = "field '" + setting.property + "' contains an invalid finite number.";
                    return false;
                }
            }

            switch (setting.kind)
            {
                case "vector2": if (fieldType != typeof(Vector2)) return TypeMismatch(setting, fieldType, out error); value = new Vector2(numbers[0], numbers[1]); return true;
                case "vector3": if (fieldType != typeof(Vector3)) return TypeMismatch(setting, fieldType, out error); value = new Vector3(numbers[0], numbers[1], numbers[2]); return true;
                case "vector4": if (fieldType != typeof(Vector4)) return TypeMismatch(setting, fieldType, out error); value = new Vector4(numbers[0], numbers[1], numbers[2], numbers[3]); return true;
                case "rect": if (fieldType != typeof(Rect)) return TypeMismatch(setting, fieldType, out error); value = new Rect(numbers[0], numbers[1], numbers[2], numbers[3]); return true;
                case "quaternion": if (fieldType != typeof(Quaternion)) return TypeMismatch(setting, fieldType, out error); value = new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]); return true;
                case "bounds": if (fieldType != typeof(Bounds)) return TypeMismatch(setting, fieldType, out error); value = new Bounds(new Vector3(numbers[0], numbers[1], numbers[2]), new Vector3(numbers[3], numbers[4], numbers[5])); return true;
                case "color": if (fieldType != typeof(Color)) return TypeMismatch(setting, fieldType, out error); value = new Color(numbers[0], numbers[1], numbers[2], numbers[3]); return true;
                default: error = "unsupported vector kind '" + setting.kind + "'."; return false;
            }
        }

        private static bool TryResolveScenePath(string assetPath, bool removeExtension, out object scenePath, out string error)
        {
            scenePath = null;
            error = null;
            SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(assetPath);
            if (sceneAsset == null)
            {
                error = "scene path '" + assetPath + "' is not a valid Scene asset.";
                return false;
            }

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            bool enabledInBuild = false;
            for (int i = 0; i < buildScenes.Length; i++)
                if (buildScenes[i].enabled && string.Equals(buildScenes[i].path, assetPath, StringComparison.Ordinal))
                {
                    enabledInBuild = true;
                    break;
                }
            if (!enabledInBuild)
            {
                error = "scene '" + assetPath + "' must be enabled in Build Settings before a game can load it.";
                return false;
            }

            scenePath = removeExtension && assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                ? assetPath.Substring(0, assetPath.Length - 6)
                : assetPath;
            return true;
        }

        private static void SetProperty(SerializedProperty property, string kind, object value)
        {
            switch (kind)
            {
                case "string":
                    property.stringValue = (string)value;
                    break;
                case "scene":
                    if (property.propertyType == SerializedPropertyType.String)
                        property.stringValue = (string)value;
                    else
                    {
                        SerializedProperty scenePath = property.FindPropertyRelative("scenePath");
                        if (scenePath == null)
                            throw new InvalidOperationException("UIWSceneReference field is missing its serialized scenePath value.");
                        scenePath.stringValue = (string)value;
                    }
                    break;
                case "bool": property.boolValue = (bool)value; break;
                case "int": property.intValue = (int)value; break;
                case "float": property.floatValue = (float)value; break;
                case "double": property.doubleValue = (double)value; break;
                case "long": property.longValue = (long)value; break;
                case "arraySize": property.arraySize = (int)value; break;
                case "layerMask": property.intValue = ((LayerMask)value).value; break;
                case "enum": property.enumValueIndex = Array.IndexOf(property.enumNames, ((Enum)value).ToString()); break;
                case "vector2": property.vector2Value = (Vector2)value; break;
                case "vector3": property.vector3Value = (Vector3)value; break;
                case "vector4": property.vector4Value = (Vector4)value; break;
                case "vector2Int": property.vector2IntValue = (Vector2Int)value; break;
                case "vector3Int": property.vector3IntValue = (Vector3Int)value; break;
                case "rect": property.rectValue = (Rect)value; break;
                case "rectInt": property.rectIntValue = (RectInt)value; break;
                case "quaternion": property.quaternionValue = (Quaternion)value; break;
                case "bounds": property.boundsValue = (Bounds)value; break;
                case "boundsInt": property.boundsIntValue = (BoundsInt)value; break;
                case "color": property.colorValue = (Color)value; break;
                case "asset": property.objectReferenceValue = (UnityEngine.Object)value; break;
            }
        }

        private static bool TypeMismatch(UIWScriptField setting, Type fieldType, out string error)
        {
            error = "field '" + setting.property + "' kind '" + setting.kind + "' does not match serialized field type " + fieldType.FullName + ".";
            return false;
        }

        private static bool PrefixError(UIWElement element, string className, string message, out string error)
        {
            error = "Element '" + element.id + "', component '" + className + "': " + message;
            return false;
        }
    }
}
