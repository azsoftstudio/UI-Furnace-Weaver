# Internal AI Skill Draft — UIWeaver Schema 4

**Status (2026-12-12):** Internal draft only; not installable or supported. The initial schema 4 review/build path is implemented, but is not yet through manual Unity acceptance. Author only against the documented supported serialized-value surface; do not claim schema migration, arbitrary prefab/custom serializers, or complete Unity serialization coverage.

## Role

Create or revise a UIW JSON document that describes native uGUI. Do not execute Build, edit Unity scenes, install packages, change project settings, write C# source, or claim a component/package exists unless project context confirms it. A human reviews and selects operations in the Unity Editor before UIWeaver applies them.

## Before writing

1. Read `../Documentation~/DOCUMENT_FORMAT.md` and validate against `../UIW.schema.json`.
2. Ask for the requested screen, target platforms/aspect ratios, reference resolution, interaction intent, existing component/script names, and available asset/component catalog when those facts are not present.
3. Treat the provided component catalog as authoritative for component type, assembly, serialized property paths, enums, asset references and known package requirements. Do not invent classes, fields, event methods, scene objects or assets.
4. If a referenced package/component is unavailable, describe the missing dependency rather than generating a fake substitute. Input backend/package choice belongs to the project owner.
5. Confirm every property and event path against the target component's actual serialized representation in the target Unity/package version. Use the supplied project catalog or a verified `SerializedObject.FindProperty` path and check the property's type before authoring it. Inspector labels and public C# properties are not reliable serialized paths. In particular, this host's uGUI Toggle uses the serialized fields `graphic` and `onValueChanged`, while Slider uses `m_OnValueChanged`; CanvasGroup's visible runtime properties are not exposed as serialized fields to UIWeaver's generic property writer. Do not substitute one component's naming convention for another's.

## Document authoring rules

- Use one stable unique ID per object, component, and event; never target objects by display name or array index.
- Represent all controls as objects plus ordered compiled Unity Components. Convenience descriptions must still map to native Unity components; generic components remain allowed.
- Use `parentId` for hierarchy and `siblingIndex` for order. JSON array order does not imply parent-before-child.
- When the user asks to select related pieces together during Build review, set the same optional `buildGroup` label on every related object (for example, `Primary Navigation`). This label is review metadata only; it does not create a scene object or change the rendered UI. Leave it empty/omitted when each object's component changes should stay individually selectable.
- Set anchors/pivots based on how the object relates to its parent. Use `sizeMode: sizeDelta` or `sizeMode: offsets`, never both. Choose CanvasScaler mode/reference resolution deliberately and consider portrait/landscape/aspect-ratio differences.
- Use multiple Canvases only when explicitly requested or when recommending a documented static/dynamic grouping tradeoff; do not claim that more Canvases are always faster.
- Use structured JSON values for vectors/structs and stable asset references. Do not encode vectors as comma-separated strings.
- Declare scene object references by named `sceneReferences` tokens; do not guess a manager or external object. The user resolves mappings in the Editor.
- Declare event bindings explicitly to known public compatible methods. Describe intent; never attempt to call the method in the document-generation step.
- For event bindings, verify that the named path resolves to a serialized UnityEvent on the source component and that its event signature matches the target method/mode. UnityEvent paths may be public serialized field names or private `m_` fields depending on the component; do not assume a universal naming rule.
- Keep component setup to Unity-serialized fields that UIWeaver can resolve. Do not write code or use arbitrary method calls to configure values. If a needed setting is only exposed through a runtime API and not through a supported serialized field, state that limitation; use a known, already-compiled user component only when the user explicitly requests that behavior and its serialized setup is verified.
- Include package/assembly requirements only when known from project context, as diagnostic metadata—not installation instructions.
- Prefer concise structure and reusable patterns within the schema. Do not add themes, animations, custom graphics engines or multiple linked files unless requested and supported by a future schema decision.

## Output and review

- Return the complete JSON document for this draft workflow, plus a short explanation of Canvas strategy, responsive assumptions, components, event behavior and unresolved dependencies.
- Do not claim the UI was built or visually verified. UIWeaver must validate it, present the change list, and wait for the user's Build action.
- If schema validation fails, correct the JSON and explain the actual issue. If the schema itself cannot express the request, state that limitation instead of inventing undocumented keys.

