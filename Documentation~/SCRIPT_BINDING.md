# Generic Unity Component Binding

UIWeaver elements are GameObjects with a RectTransform. Built-in `Text`, `Button`, and `Image` element types remain as convenience presets. Schema version 3 adds `Node`, which creates only the GameObject and RectTransform so the document can attach runtime `Component`s through `components`.

This includes UGUI controls, TextMeshPro components, and custom controls or behaviors shipped by third-party Unity assets, provided the component type is compiled into a player/runtime assembly and can be added to a GameObject. The type list is discovered from compiled assemblies; UIWeaver does not maintain a hard-coded catalog of third-party controls.

```json
{
  "type": "Node",
  "components": [
    {
      "className": "Vendor.RadialCommandWheel, Vendor.UI",
      "fields": [
        { "property": "radius", "kind": "float", "value": "160" },
        { "property": "style", "kind": "enum", "value": "Compact" },
        { "property": "icon", "kind": "asset", "value": "Assets/UI/Icons/Command.png" }
      ]
    }
  ]
}
```

`className` may be a namespace-qualified type name when unique, or an assembly-qualified type name when needed. The class must be a concrete `Component` in a runtime/player assembly. The generated GameObject already has a `RectTransform`; do not list `Transform` or `RectTransform` as a component.

## Configuring serialized fields

`property` is the Unity serialized field path used by `SerializedObject.FindProperty`, not an arbitrary C# property setter. Use public fields or private `[SerializeField]` fields. Dotted paths can address nested `[Serializable]` objects. Unity array/list paths are supported, for example `options.Array.size` with `kind: "arraySize"`, then `options.Array.data[0].label`. Array size entries are applied before indexed values. The binder validates component types, fields, value kinds, and asset references before modifying the active scene.

Supported field kinds are `string`, `bool`, `int`, `long`, `float`, `double`, `enum`, `vector2`, `vector3`, `vector4`, `vector2Int`, `vector3Int`, `rect`, `rectInt`, `quaternion`, `bounds`, `boundsInt`, `layerMask`, `color`, `arraySize`, `asset`, `scene`, `element`, and `component`. Vector/color/rect/quaternion/bounds values are comma-separated invariant-culture numbers. Bounds values contain center (or integer position) followed by size. `asset` values are project-relative Unity asset paths and must match the target field type. `scene` values are project-relative Scene asset paths; the Scene must be enabled in Build Settings and the target field must be `string` or `UIWSceneReference`.

`kind: "component"` references a component on the same element; `value` names its component type. `kind: "element"` uses `value` for another UIW element ID and can set a `GameObject`, `Transform`, or component field. Add `targetComponent` when the destination field is an abstract/base component type or when more than one component could match. References are checked before scene changes and assigned after all configured components exist.

The older `scripts` list remains readable for schema versions 1–2 and schema version 3 documents; it is treated as a component list. New schema version 3 documents should use `components` for both scripts and UI controls. A component class can be configured once per element; use separate elements when multiple instances of the same component type are required.

## Scope and limits

This is an open component model rather than a hard-coded catalog of third-party controls: UIWeaver does not need a built-in adapter for each asset. It adds the referenced compiled component and assigns its supported Unity-serialized fields. It cannot embed/compile C# source, invoke arbitrary methods, set nonserialized runtime state or C# property setters, create Editor-only components, or configure UnityEvent persistent-call graphs in this version. Some third-party controls also require companion components, runtime managers, or asset setup; list their runtime components and configure their serialized fields/assets/references in the document.

Type lookup and field preparation are cached/bounded to the Editor Build operation. No reflection or JSON processing is added to per-frame runtime work. Components may have their own runtime CPU and memory costs.
