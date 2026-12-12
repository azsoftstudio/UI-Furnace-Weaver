# UIW Document Format — Schema 4 Draft

**Status (2026-12-11):** Schema 4 parsing, lossless JSON value preservation, structural validation, review-plan integration, project-aware type/asset checks, Scene-reference assignment, and an incremental Scene builder are implemented as an initial translator. It handles object hierarchy, RectTransforms, multiple/nested Canvas settings, compatible compiled Components, supported serialized values/references—including explicit GameObject, RectTransform, Component, asset, and Scene references—and reviewed persistent UnityEvent bindings. Schema 1–3 documents remain supported by their existing path. Schema 4 migration from schemas 1–3 is not implemented. The current binder does not cover every Unity serialization feature or arbitrary prefab/custom-serializer workflows, and the JSON Schema is documentation—not proof every runtime rule is fully equivalent.

**Current-schema additive field:** The implemented schema 1–3 reader also accepts optional `buildGroup` on an element. This backward-compatible Editor-review label groups related selectable changes and does not affect the generated UI. It is documented here for the authoring contract but does not make the rest of this schema 4 draft supported.

**File:** JSON text. Continue using `.json` until a `.uiw` ScriptedImporter is implemented in a later approved phase. The custom extension does not change the JSON encoding.

## Goals and boundaries

- Describe native uGUI as ordinary GameObjects, RectTransforms, Canvases and compiled Unity Components.
- Let documents compose arbitrary compatible compiled Components; convenience element types never form a closed catalog.
- Make responsive layout, multi-Canvas organization, component values, references and event bindings explicit and machine-readable.
- Keep Unity input backends user-selected and package-optional. The document may name input-related components and declare package requirements; it cannot install packages or change project settings.
- Keep executable C# out of JSON. Component types must already compile in the target project.
- Keep the format useful to document-authoring tools with stable IDs, structural JSON values, a formal schema and bounded, comprehensible examples.
- Preserve the source document as the canonical intent. A Build selection is an application choice; omitting an operation does not change the document or imply deletion.
- Treat Unity's own compiled Components and serialized fields as the extension mechanism, not a UIWeaver-owned catalog of control types. A custom or third-party control is representable when its required GameObjects/components and serialized setup can be described and its code/dependencies are present.

## Version fields

- `format` is the literal discriminator `uiw`.
- `schemaVersion` identifies the document structure. Schema 4 is the current generic object model; schemas 1–3 remain accepted through their legacy translator. Older schemas are not automatically migrated to schema 4.
- `version` is the document author's content revision in `MAJOR.MINOR.PATCH`. A format migration that preserves interface meaning may leave this content version unchanged. Content changes use the normal content revision policy.
- The standalone package [`CHANGELOG.md`](../CHANGELOG.md) records package and example changes. It is not embedded in a UIW document.

## Top-level structure

```json
{
  "format": "uiw",
  "schemaVersion": 4,
  "version": "2.0.0",
  "name": "Mission HUD",
  "requirements": [],
  "sceneReferences": [],
  "objects": []
}
```

Objects are stored in one flat array for straightforward indexing and ID validation. `parentId` defines hierarchy, so parents may appear before or after children. `siblingIndex` determines sibling order and therefore draw order; array order is not a hierarchy rule. Object, component and event IDs must be unique across the document.

## Object and Canvas model

Every UI object has one stable logical `id`, a `parentId` (another object ID or `null` for a scene root), a name, an active flag, a full RectTransform description, and an ordered component list. A Canvas is an ordinary object with an additional `canvas` block. This keeps nested Canvas objects in the same hierarchy model as other objects. A descendant belongs to the nearest ancestor Canvas. A Canvas root must have no parent; a nested Canvas object is parented under an object in its containing Canvas.

`buildGroup` is optional Editor review metadata on an object (up to 128 characters). Labels are trimmed and matched case-insensitively; the first spelling is shown in the review. Objects with the same nonblank label are offered together as one selectable build group; component operations attached to those objects appear inside that group. It is not a Unity component or hierarchy object and has no effect on the generated interface. If omitted, the review keeps the object's and its configured component changes individually selectable.

```json
{
  "id": "6a4b0d4c-1a22-4bc3-9d6f-20b7793890c3",
  "parentId": null,
  "siblingIndex": 0,
  "name": "StaticBackgroundCanvas",
  "active": true,
  "rectTransform": {
    "anchorMin": { "x": 0.0, "y": 0.0 },
    "anchorMax": { "x": 1.0, "y": 1.0 },
    "pivot": { "x": 0.5, "y": 0.5 },
    "sizeMode": "offsets",
    "offsetMin": { "x": 0.0, "y": 0.0 },
    "offsetMax": { "x": 0.0, "y": 0.0 },
    "anchoredPosition3D": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "localRotationEuler": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "localScale": { "x": 1.0, "y": 1.0, "z": 1.0 }
  },
  "canvas": {
    "renderMode": "screenSpaceOverlay",
    "pixelPerfect": false,
    "sorting": { "layerName": "Default", "order": 0 },
    "scaler": {
      "mode": "scaleWithScreenSize",
      "referenceResolution": { "x": 1920, "y": 1080 },
      "screenMatchMode": "matchWidthOrHeight",
      "matchWidthOrHeight": 0.5,
      "referencePixelsPerUnit": 100.0
    },
    "raycaster": { "enabled": false }
  },
  "components": []
}
```

### RectTransform sizing rule

`sizeMode` is exactly one of:

- `sizeDelta`: specify `sizeDelta` in addition to anchors. This matches Unity's size delta relative to the anchor span.
- `offsets`: specify `offsetMin` and `offsetMax`. This is the edge-offset representation used for stretched anchors.

The schema rejects mixed/incomplete size representations. For non-stretched anchors, `sizeDelta` is the simplest representation. For fill/edge layouts, `offsets` expresses inset behavior directly. Anchors and pivot are normalized parent-relative coordinates in the same convention as Unity RectTransform. Rotation is Euler degrees; scale is local scale.

CanvasScaler settings are explicit. `scaleWithScreenSize` uses the design reference resolution and a screen match policy; it does not promise that every aspect ratio will look correct by itself. Anchors, layout components, optional safe-area behavior and human preview across target aspect ratios still matter. The actual display resolution is a runtime property, not copied into the document as a fixed target.

### Defaults and hierarchy rules

- The document must contain at least one Canvas object. All UI objects must be descendants of a Canvas object; multiple root canvases are allowed.
- A root Canvas object's `parentId` is `null`. A nested Canvas object has a regular object parent and follows Unity's native nested Canvas constraints; conflicting requested modes are a validation error.
- `active` is required and has no implicit default. `components` may be an empty array, but is required. Empty `events`, `requirements`, and `sceneReferences` arrays may be omitted and are interpreted as empty.
- `canvas.pixelPerfect` defaults to `false`; omitted sorting defaults to layer `Default`, order `0`, `overrideSorting:false`. `raycaster.enabled` is required and has no implicit default.
- CanvasScaler mode is required. For constant pixel size, omitted `scaleFactor` defaults to `1`. For scale with screen size, reference resolution, match mode and match factor are required. For constant physical size, unit, fallback DPI and default Sprite DPI are required. Omitted reference pixels per unit defaults to Unity's value `100`; world-space dynamic pixels per unit defaults to `1`.
- These defaults are migration/build semantics and must be implemented centrally; document authors should not need to guess omitted settings. The JSON Schema marks structural requirements, while the semantic validator enforces hierarchy and cross-field rules.

Canvas `renderMode` values are `screenSpaceOverlay`, `screenSpaceCamera`, and `worldSpace`. Camera and external scene-object links use named `sceneReferences`; they are resolved in the Editor's reviewed build plan. A nested Canvas follows Unity's native hierarchy/rendering constraints. Canvas scaler modes are `constantPixelSize`, `scaleWithScreenSize`, and `constantPhysicalSize`; mode-specific fields are validated by the builder.

## Components and property values

`components` is ordered. Each entry has a stable `id`, identifies a compiled Component by namespace-qualified `type` and optional simple `assembly` name, and provides a `properties` array of Unity serialized property paths and JSON values. Component IDs are document-wide unique so references remain unambiguous even when a Unity type permits multiple instances on one object. Use assembly qualification when a type name is ambiguous. Component order is preserved for deterministic generation, but the builder still validates Unity/package requirements before adding components.

This is an open component model, not a closed list of supported controls: a UI control is described as its GameObject hierarchy plus the components on each object. The builder must allow concrete, addable runtime Components (including user and third-party MonoBehaviours) subject to serialized-field support and dependency validation. Unity's `[RequireComponent]` behavior and components that add dependencies as a side effect must be detected/reviewed where the Editor API permits; they must not be represented as arbitrary code execution. A script name alone cannot supply missing code: the type must compile in the project. JSON configures serialized fields, not arbitrary properties, methods, constructors, or `Awake`/`OnEnable` behavior.

Some package controls are distributed as prefabs or need package-specific setup beyond components and serialized fields. The object/component model can describe their hierarchy when those parts are exposed, but this draft does **not** promise universal prefab instantiation, custom inspector workflows, editor-only setup actions, or lossless support for package-defined serializers. Such cases need an explicit prefab/adapter capability in a later design or must be reported as unsupported. This boundary prevents “any component type can be named” from being mistaken for “every package workflow is automatically reproduced.”

`RectTransform`, `Canvas`, `CanvasScaler`, and the standard `GraphicRaycaster` are represented by the object's `rectTransform` and `canvas` blocks. Do not list duplicate copies in the generic component array. Other compatible raycasters and third-party Components may be added generically.

```json
{
  "id": "c6a202ca-28b8-47ae-b6ba-03ad39693e94",
  "type": "UnityEngine.UI.Button",
  "assembly": "UnityEngine.UI",
  "properties": [
    { "path": "m_Interactable", "value": true },
    { "path": "m_Navigation.m_Mode", "value": { "$enum": "Automatic" } }
  ]
}
```

Use JSON-native strings, booleans, numbers, arrays and objects. Vectors and structs use named fields (`{"x":0,"y":1}`), not comma-delimited strings. The serialized-property adapter defines the accepted object shapes for Unity types and reports unsupported types explicitly. A JSON value does not grant access to arbitrary C# properties, methods or nonserialized fields.

Reserved reference value shapes:

```json
{ "$asset": { "guid": "32-hex-unity-asset-guid", "fileId": "local-file-id", "type": "UnityEngine.Sprite" } }
{ "$builtinAsset": { "resourcePath": "LegacyRuntime.ttf", "type": "UnityEngine.Font" } }
{ "$object": { "objectId": "document-object-id" } }
{ "$transform": { "objectId": "document-object-id" } }
{ "$component": { "componentId": "document-component-id" } }
{ "$sceneReference": "mainCamera" }
```

Asset GUID + local file ID identifies assets and sub-assets without relying on a path that changes when moved. `fileId` is a string to avoid integer precision loss in external tooling. A project scanner can show the asset path as readable diagnostic context. Built-in resources use a separate explicit reference and are validated against the targeted Unity version. `$object` references a document GameObject, `$transform` references its RectTransform, and `$component` references a declared Component ID; these must resolve within the same document. The transform reference supports native UGUI slots such as ScrollRect content/viewports and Slider fill/handle RectTransforms. Scene references are explicitly declared by key in `sceneReferences`, carry an expected Unity object/component type, and must be mapped by the user in the Editor when they cannot be resolved from the project context. UIWeaver must not guess a manager or scene object.

The target is the complete Unity-serialized field surface that can be represented and assigned safely: primitives, enums, nested structs, arrays/lists, and UnityEngine.Object references, through adapter-defined JSON shapes. The component model stays open; support is not limited to UI control types. The contract is to preserve a supported serialized value exactly. If a field shape cannot be represented, validation/migration must report its component and property path and block the affected operation instead of silently resetting or dropping the value. Arbitrary runtime C# setters/methods and nonserialized state are outside serialized configuration. `[SerializeReference]` managed polymorphic fields, persistent UnityEvent wiring, and package-defined custom serialization require explicit adapters before they can be claimed as supported.

## Package requirements and diagnostics

`requirements` is optional metadata, not an installer command:

```json
"requirements": [
  { "kind": "package", "id": "com.unity.inputsystem", "version": "1.0.0-or-compatible-range", "reason": "Input module referenced by this document" }
]
```

The version expression syntax must be finalized before implementation (the example text is illustrative). UIWeaver checks declared requirements against project packages and also detects unresolved referenced component types/assemblies. A declaration is not proof that a package exists, and a missing type may have an unknown origin if the document/project catalog does not identify its package. Diagnostics must say which case applies. UIWeaver never installs a package, edits Package Manager manifests, or changes Active Input Handling.

## Events

Events are declarative links between a Unity serialized event and a public compatible method. The builder validates source event path, target object/component, method visibility/signature, argument mode/type, and duplicate bindings before scene mutation. It serializes a persistent UnityEvent listener for Editor-built scene content; it does not invoke the method during generation. UnityEvent's dynamic event argument and persistent-call static argument modes must retain Unity semantics. A no-argument example may omit `argument`; non-void/static argument modes require a typed argument value. The exact set of supported argument types follows the UnityEvent API/version and must be stated in diagnostics; unsupported signatures are errors, not silently converted calls.

```json
"events": [
  {
    "id": "6f5d4145-1c30-4fea-9db8-1c46abcb2731",
    "source": { "objectId": "play-button-id", "componentId": "button-component-id", "eventPath": "m_OnClick" },
    "target": { "objectId": "play-handler-id", "componentId": "handler-component-id", "method": "StartGame" },
    "callState": "runtimeOnly"
  }
]
```

The current builder supports reviewed persistent UnityEvent listener additions for compatible serialized UnityEvent fields. Existing listeners are preserved, and an identical target/method binding is not added twice; this implementation does not yet update an existing listener when only its static argument or call state differs, nor does it offer reviewed listener removal/replacement. Event targets may refer to a document component or an assigned scene reference. These limits should be resolved before claiming full UnityEvent parity.

## Migration from schema versions 1–3

Migration occurs in memory before validation/build and does not silently rewrite the source file. The user may explicitly save the migrated document as a separate operation later; source overwrite is not part of automatic migration. Migration changes representation only: it must preserve values, hierarchy, component order, references, and behavior wherever the target schema can express them. It must not “improve” or normalize UI behavior as a side effect. If equivalence cannot be established, emit a diagnostic and block the affected build/save operation until the user resolves it; never silently discard data or claim a lossless migration.

- **v1 Text/Button:** Create a v4 Canvas object from `canvas`; map each source element to a v4 object with the same stable ID and parent relation. Convert legacy centered position/size to centered anchors/pivot plus `sizeDelta`. Map Text to `UnityEngine.UI.Text` fields (`m_Text`, `m_FontData.m_FontSize`, `m_Color`, `m_FontData.m_Alignment`, `m_RaycastTarget`) and the legacy built-in font reference. Map Button to `UnityEngine.UI.Image` + `UnityEngine.UI.Button`, with a child stretched `Text` label matching current builder behavior. Give every synthesized ID a deterministic UUIDv5 derived from a fixed UIWeaver migration namespace, the source element ID, and a role discriminator (for example `button-label`); detect collisions and fail migration rather than generating a random ID. Preserve empty Button labels by creating a disabled/blank label, not by rejecting the button.
- **v2 Image:** Apply v1 conversion and convert `spritePath` into an asset reference using Unity's asset database to resolve GUID/local file ID. If the asset is missing or not a Sprite, migration reports an error rather than retaining a guessed reference.
- **v3 generic Node/components:** Apply the generic object conversion, retain component ordering/serialized field values and legacy `scripts` as components (legacy `scripts` before `components`, matching current builder application order), and translate legacy asset paths to asset references when resolvable. Derive missing component IDs deterministically from the stable owner ID, source list (`scripts` or `components`), and source index; resolve legacy type-based component references during the same migration pass. Existing v4 IDs are never regenerated.
- Preserve document `version` if the migrated interface meaning does not change. The migration result uses `schemaVersion: 4` in memory and reports all conversions/warnings.
- Do not assume every v3 typed value can be losslessly converted: unsupported values, ambiguous component types, and unresolved scene/asset references become explicit migration diagnostics. No partial build follows a failed migration.

This migration behavior remains a design contract; no migrator is implemented yet.

## Semantic validation beyond JSON Schema

JSON Schema validates shape and primitive types. The Unity Editor validator must additionally check:

- IDs are unique across all objects and event IDs; parents exist; hierarchy is acyclic; sibling indices are unique per parent and deterministic.
- Component IDs are unique document-wide; references/events resolve to the component ID on the expected object. Property paths may not be assigned twice on the same component.
- Canvas roots and nested Canvas placement are legal; every UI object belongs under a Canvas; screen-space camera/world-space dependencies are present and resolvable.
- RectTransform sizing forms are complete and mutually exclusive; numeric values are finite; values meet documented Unity constraints.
- Component type exists, is concrete and runtime-compatible; required package/assembly/type is available; property path is serialized and compatible with the JSON value kind. Missing types/dependencies and fields requiring an unavailable adapter are reported with the object/component/property location.
- Asset GUID/file ID/type, document object/component references and scene-reference mappings resolve and are assignable to destination fields.
- Events resolve to compatible Unity event signatures and eligible public methods; event operations will not clear unrelated listeners.
- Conflicting layout control (for example, a LayoutGroup driving a child whose RectTransform values are also explicitly forced) produces a useful warning unless the configuration is intrinsically invalid.

Unknown top-level/schema fields are errors in schema 4 so misspellings do not appear to succeed. Extensibility is through generic components and their serialized properties, namespaced extension data only if later specified, and formal schema revisions—not silent arbitrary properties.

## Deferred from this schema phase

Arbitrary existing UI export, scene-object identity for round-tripping, scoped document patch files, `.uiw` importer, UI Toolkit/IMGUI generation, runtime JSON loading, a UIWeaver input framework, custom theme/animation/procedural-graphics systems, and universal package adapters remain outside the Phase 1 deliverable. This spec records no decision about marker components versus a sidecar identity manifest for scene export.

