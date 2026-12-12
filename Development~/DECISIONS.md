# UIWeaver Technical Decisions

## 2026-12-11 — Add a document RectTransform reference kind

**Decision:** Schema 4 adds `{ "$transform": { "objectId": "..." } }` as a typed reference to a document object's generated RectTransform. The parser validates the referenced object, review dependencies include it, and the Editor builder resolves it after object creation.

**Reasoning:** Native UGUI components such as ScrollRect and Slider contain serialized RectTransform fields. A GameObject reference cannot be assigned to those fields, and RectTransform is implicit rather than a separately declared component ID. A distinct marker keeps the JSON intent typed and lets ordinary generic component composition configure those controls.

**Boundary:** This marker does not address general transform references to pre-existing Scene objects; those remain explicit Scene references and require a compatible declared type. Value-to-field compatibility validation still needs broader coverage.

## 2026-12-10 — Connect schema 4 to reviewed Scene translation

**Decision:** Make schema 4 usable through the existing review-first workflow. Analyze resolves available compiled Component types and field paths, validates project-dependent asset and Scene references, and creates selectable object/component/event operations with dependencies. Build revalidates the plan and applies the selected operations incrementally with Undo and cancellation.

**Reasoning:** Schema 4 is the generic object/Component bridge needed for responsive and multi-Canvas uGUI documents. It should use Unity's serialized component model rather than a closed list of named controls, while keeping the actual Scene mutation under the user's reviewed Build action.

**Boundary:** This is an initial translator, not universal Unity serialization support. Automatic migration from schemas 1–3, prefab/custom-serializer adapters, layout-specific semantics, broad serialized type coverage, and UnityEvent update/removal remain open. Unity Editor compilation and manual acceptance are required before calling the implementation stable.

## 2026-12-10 — Improve hierarchy icon contrast in the light theme

**Decision:** Apply a restrained dark tint to the UI Hierarchy GameObject and Canvas icons in the light Editor theme, and leave them untinted in the dark theme.

**Reasoning:** The default GameObject icon had too little contrast against the light hierarchy background. A theme-specific icon tint addresses legibility while preserving Unity's familiar icon and native hierarchy styling.

**Boundary:** Verify the result in the Unity light and dark themes, including selected rows and Canvas entries.

## 2026-12-10 — Describe AI as an optional prototyping path

**Decision:** Position UIWeaver as an AI-friendly Unity UI prototyping bridge from supported UIW JSON to native uGUI, while stating that AI is optional and users review Scene changes before building. Explain reduced repetitive setup and document-driven iteration, and label dedicated side-by-side comparison and temporary preview as future work.

**Reasoning:** The product value includes turning AI-drafted UI concepts into Unity prototypes and revising them quickly, not only translating files. Honest limits preserve trust while describing the intended design exploration workflow.

**Boundary:** Current planner and builder support schema 1–3; do not imply schema 4 Canvas/layout features or a built-in multi-variant comparison tool are available.

## 2026-12-10 — Keep action colors in the hierarchy and README keywords natural

**Decision:** Use green Add and amber Update status only in UI Hierarchy rows; keep the Inspector's Change value neutral. Write the public README with a concise, descriptive title and natural phrases such as Unity UI generator, JSON-to-uGUI, and Unity Editor tool. Do not add keyword lists or claim search rank.

**Reasoning:** Hierarchy coloring supports scanning many planned objects, while repeating it in the Inspector drew attention away from the actual property preview. Clear product wording helps users and repository search understand the package without keyword stuffing. Search position depends on platform indexing and repository metadata beyond README text.

**Boundary:** The README describes current schema 1–3 build support and existing schema 4 limits accurately. Search visibility is not guaranteed by a README edit.

## 2026-12-10 — Make the Inspector preview recognizable and preserve build outcomes

**Decision:** Place Unity's built-in Inspector icon before the Inspector heading. Tint the Inspector Change value field with the theme-aware semantic color: muted green for Add and muted amber for Update. After successful builds, leave the progress window open for 1.2 seconds to show the result, then close it. Keep failed or canceled build windows open with their result and copy action available.

**Reasoning:** The icon helps users recognize the familiar Inspector preview, and the tinted value field makes the selected object's planned action easy to scan. A brief success result confirms completion without leaving a redundant window open; failures need to remain available for diagnosis.

**Boundary:** The delay uses the UI Toolkit scheduler on the shown window. Confirm exact timing, icon availability, and colors in both Editor themes; canceled and failed paths must remain open.

## 2026-12-10 — Use semantic color for Add and Update status

**Decision:** Show Add operations in the existing theme-aware success color and Update operations in the theme-aware warning/amber color. Apply the same semantic color to the operation status at the right of each hierarchy row and to the Inspector's Change value. Align the `Read only` Inspector note to the far right of the heading row.

**Reasoning:** These restrained status colors follow the existing error/warning/success palette and let users scan the plan without reading every row. Keeping the same cues in the Inspector makes the selected hierarchy status easy to confirm.

**Boundary:** Other actions keep their normal Editor text color. Check contrast in both Unity themes and at narrow docked widths.

## 2026-12-10 — Put the selection fraction beside the hierarchy title

**Decision:** Display only the selected/total fraction (for example, `81 / 81`) at the right edge of the `UI Hierarchy` title row. Set the Document Builder `EditorWindow.minSize` to 480 × 520 pixels in `CreateGUI`, keeping it a minimum constraint rather than changing the initial/default window size.

**Reasoning:** The hierarchy context explains the fraction, while removing the words “changes included” keeps it compact. A minimum width preserves the picker and selection controls; a minimum height protects the stacked hierarchy/Inspector panes and fixed Build footer from collapsing into an unusable layout.

**Boundary:** Verify the minimum size, right alignment, and fraction at normal and docked Editor layouts. Unity may apply different resizing behavior to docked windows.

## 2026-12-10 — Use text for a static selection count

**Decision:** Show the included/total change count as one compact, theme-native label beneath the selection controls. Let the Select All checkbox's checked, mixed, and empty states communicate the visual selection state. Do not use a progress bar for a selection summary.

**Reasoning:** A progress bar suggests an operation advancing toward completion. In the rendered window, a width-limited full blue bar looked clipped and competed with Build. The checkbox already provides the state cue, so the count needs only a short textual confirmation.

**Boundary:** Keep the count visible once, and check wrapping in the Unity Editor at narrow docked widths.

## 2026-12-10 — Keep the analyzed review header compact

**Decision:** In the analyzed state, use the status summary for readiness and diagnostic counts, then show only the target Scene before the review section. Keep the first-run subtitle and read-only analysis explanation before analysis. Name the outer foldout `Review changes`, leaving `UI Hierarchy` to label its actual pane. Show diagnostic totals in the status badges and the selected/total change count once in a compact, width-limited included-change meter; do not repeat those counts in foldout headings or status badges.

**Reasoning:** The screenshot showed a second instruction after the readiness summary, a completed-analysis note repeating the read-only explanation, diagnostic/plan totals repeated in foldouts and badges, and two nested labels both describing the hierarchy. These compete with the actual review surface. The compact header keeps status, target, and action in a clear order.

**Boundary:** Keep first-run guidance visible before analysis. Check the saved window and docked layouts in Unity to ensure the reduced header still makes the next action obvious.

## 2026-12-09 — Show selection coverage once, with a clear group action (superseded 2026-12-10)

**Decision:** Keep the review section title free of changing totals. Show selected/total changes once in a compact native `ProgressBar` immediately below the selection controls, with no explanatory paragraph. Use a standard labeled `Select group` button to open a native `GenericDropdownMenu` whose checkmarks reflect fully selected groups.

**Reasoning:** The prior section repeated the same count in the title and a long sentence, making the control area noisy. A small meter gives both a numeric count and a fast visual read. A standard button makes group selection easier to recognize than the flat toolbar menu while preserving Unity's theme and menu behavior.

**Boundary:** Superseded by the 2026-12-10 decision to use a compact text count; the ProgressBar looked like build progress in the rendered window.

## 2026-12-09 — Keep review actions visually attached to their content

**Decision:** Use Unity's toolbar styling only inside a `Toolbar`; use standard labeled buttons for contextual actions. Place per-diagnostic copy beside the selected diagnostic details and report/build-log copy at the lower right after the content it copies. Put group selection in the same native toolbar as the hierarchy's bulk-selection control.

**Reasoning:** Toolbar-style controls outside a toolbar can look flat and detached. A copy action is easiest to find after reading the message it applies to; aligning it to the section's lower right keeps it secondary and predictable. The hierarchy selection toolbar is the natural context for all/group selection.

**Boundary:** Keep active-theme native control styling. Do not add hard-coded colors, one-off button chrome, or a separate copy toolbar.

## 2026-12-09 — Make diagnostics explicit and easy to share

**Decision:** Keep diagnostics in the UIWeaver review window and add an explicit clipboard action for the complete diagnostic report, plus per-item copy and copy actions for build outcomes. Include document/Scene context and stable diagnostic codes where available. Do not silently create log files or rely on Console output when developers need to share a report.

**Reasoning:** Copying selected, structured context is quick and avoids screenshots while keeping the user in control of what is shared. Automatic files add cleanup, privacy, and stale-report questions; Unity Console remains useful for engine logging but is not the primary report UX.

**Format direction:** Keep UIW as structured JSON data. CSS describes browser presentation and selectors; it does not naturally express Unity GameObject hierarchy, arbitrary compiled Components, serialized Unity references, Canvas settings, and UnityEvents. If shared theme tokens become useful, represent them as a first-class UIW theme structure or an optional input adapter rather than making CSS the canonical document.

## 2026-12-09 — Validate schema 4 references before translator use

**Decision:** Keep schema 4 as a draft that can be parsed and validated, but validate its document-level requirements, declared scene references, Canvas/scaler values, component properties, typed references, and event endpoints before accepting it. Run hierarchy ancestry checks with memoized paths so each object is visited a bounded number of times. Continue indexing available component types when one loaded assembly cannot be inspected, and surface a warning if a requested type is not found during a partial scan.

**Reasoning:** Structural validation should catch bad references and settings before the planner or a future executor can use them. Repeated parent walks become costly on deep/large documents, while a broken third-party assembly should not hide compatible components in unrelated assemblies. Unity's serialized numeric destinations are floats/ints, so schema constraints should prevent values that cannot be represented there.

**Boundary:** This does not enable schema 4 in the scene builder, resolve external asset GUIDs to project objects, or guarantee arbitrary custom component fields are valid; Editor binding/preflight must still resolve those against the installed project before any scene mutation. Unity compilation and targeted Editor validation remain required.

## 2026-12-09 — Keep review alive around broken project references

**Decision:** Treat imported assets, document values, and planned operations as fallible at Editor UI boundaries. Isolate per-asset picker failures; guard tree rows and operation indexes; resolve Sprite thumbnails/pings at use time; and convert pre-build/setup/rollback exceptions into an explicit status while restoring the window's running state.

**Reasoning:** A broken unrelated asset or a reference that becomes stale after analysis must not prevent users from reviewing other content or leave Build permanently locked. Invalid objects remain diagnosable; the preview omits entries that cannot be safely keyed. Scene mutation still requires a fresh preflight and valid operation selection.

**Trade-off:** Failures are reported and isolated where possible, but rollback failure cannot be guaranteed recoverable by UIWeaver; the user is told to check the Scene and Undo history. Unity compile and visual validation remain necessary.

## 2026-12-09 — Make Inspector asset and color values actionable

**Decision:** Show a configured Image Sprite as a named, thumbnail asset control. Clicking it selects and pings that asset in the Project window; the full path stays available as a tooltip, and missing references remain readable as missing. Show a theme-aware color swatch beside exact RGBA values in built-in UGUI previews. Use Unity type thumbnails for component headers where available, with a script icon fallback instead of a generic file icon.

**Reasoning:** A path alone does not help users find or verify an asset, and numeric color channels require mental decoding. These read-only previews give direct Unity navigation and a quick visual check while keeping the source values and Build behavior intact. HDR channel values remain visible numerically even though the swatch can only show a clamped display color.

**Boundary:** Custom Inspectors and arbitrary custom script fields remain unexecuted and unrendered. Unity compile and visual review are still required.

## 2026-12-06 — Stabilize the forward translator before reverse editing

**Planning direction:** Make AI-authored UIW → native uGUI the next foundation milestone. The canonical document should express an ordinary Unity object/component hierarchy, full supported RectTransform and Canvas/scaler settings, serialized component values, references, and events. Do not restrict authors to a UIWeaver-owned list of controls; optional presets are shortcuts over the generic model.

**Practical meaning of flexibility:** Support compatible compiled runtime Components and the values exposed by Unity's serialized data model through typed document values/adapters. JSON does not compile scripts or call arbitrary C# methods. Package-specific prefabs, custom serializers, or editor setup workflows need an explicit adapter/capability, otherwise analysis must identify the unsupported part before scene mutation.

**Workflow boundary:** Analysis/preview stay read-only. The user reviews and selects the proposed operations, then explicitly builds with validation, dependency ordering, Undo, cancellation, and recovery. The tool must not silently discard unsupported requested settings or change project/package/input settings.

**Sequence:** Complete and stabilize the forward translator first. Defer UI-to-UIW export, round-trip identity mapping, and scoped AI patches until the forward stability gate in `ROADMAP.md` passes. This is a roadmap priority, not a claim that schema 4 or its advanced Canvas/property workflows are already implemented.

## 2026-11-09 — Phase 3 review stays read-only until Phase 4

**Selection note:** The initial operation-level Select All/Select None prototype described below was superseded by the next decision, which uses document-named groups and individual ungrouped components.

**Window flow:** Use one persistent **Tools → UI Weaver → Document Builder** window for document choice, Analyze, review, and the future Build action. The separate progress window is temporary and appears only during Phase 4 execution. The legacy whole-document Build entry is hidden until it is replaced by the reviewed-selection executor.

**Decision:** The Phase 3 analysis window lets users select individual proposed operations or all/none, shows the selected count, and reports when selected operations depend on unselected operations. The Build action remains visibly disabled in this checkpoint. Scene mutation, Undo, and the separate progress/cancel window are implemented together in Phase 4.

**Reasoning:** The user must be able to review and adjust a deterministic plan before it is connected to scene mutation. The existing plan is not yet an executable, revalidated operation model; applying selected pieces through the prototype builder would silently reinterpret the document and could leave a partial scene update.

**Consequences:** Phase 3 needs Unity visual/interaction review before it closes. Phase 4 must consume the reviewed selection directly, validate its dependencies and freshness, and apply it with rollback behavior; it must not route back through the legacy whole-document Build path.

## 2026-11-09 — Use document-named groups for build review

**Decision:** Add optional `buildGroup` review metadata to each UIW element. Elements sharing the same nonblank label are reviewed and selected together; labels are trimmed and compared case-insensitively. All their object and configured-component operations appear inside that group. If omitted, each element/control and each configured Component stays individually selectable. This metadata is not rendered and does not create a GameObject. The field is additive and optional, so it does not require a schema-version increment.

**UX decision:** Remove Select All/Select None and selection by technical operation type from the primary review flow. Use the AI-authored group names plus individual checkboxes for ungrouped changes. Show readable action labels and summaries by default; place stable IDs and low-level operation data behind an opt-in Technical details foldout.

**Reasoning:** Large interfaces are easier to review as meaningful design sections such as "Primary Navigation" than as a flat list of IDs or implementation verbs. Ungrouped documents retain fine-grained control. Hiding IDs by default improves comprehension without discarding traceability for debugging.

**Consequence:** The Phase 4 executor must apply exactly the checked plan, including component-level selection and dependencies. A selected custom component must require its owning object and only its own required components; it must not accidentally require unrelated components on the same object.

## 2026-11-06 — Record the AI-to-JSON-to-UGUI roadmap

**Decision:** Maintain the cross-session implementation plan in `ROADMAP.md`. UIWeaver remains a user-controlled translator from AI-authored JSON to native Unity UI. The roadmap treats canvases, full RectTransform/layout data, and generic compiled components as document concepts; the AI skill is a separate authoring aid and never executes Build.

**Trade-off:** A comprehensive document schema gives AI and users more expressive control, but increases validation, migration, and test requirements. Multiple Canvases can isolate rebuild work for static/dynamic groups, while additional Canvas boundaries can affect batching and draw work. Therefore Canvas splitting is an explicit document choice or a measured suggestion, not an automatic universal optimization. Responsive behavior must use the combination of CanvasScaler, anchors/pivots, and layout components appropriate to the design.

**Evidence:** Unity's UI optimization guidance recommends separating static and dynamic canvases in suitable workloads, while Unity's Canvas Scaler and RectTransform documentation describes their separate roles in scaling and parent-relative layout. The roadmap records links and implementation milestones. This decision documents intended direction; it does not assert that those features are implemented.

## 2026-11-07 — Plan explicit event, dependency, and input workflows

**Decision:** Extend `ROADMAP.md` to include validated UnityEvent method bindings, same-object `RequireComponent` verification, explicit cross-object dependencies, input backend/EventSystem compatibility review, and an opt-in scene-level input remediation in the pre-build plan. The proposed Editor UX shows diagnostics and an enumerated change summary before the user's Build action.

**Trade-off:** Persistent listeners fit Editor-generated scene content and survive saving/reopening, but must be applied idempotently and without replacing user listeners. Runtime-created UI would need a distinct listener lifecycle. Unity can add `[RequireComponent]` dependencies but cannot infer arbitrary external managers or configure their fields. Input settings and package installation are project-level decisions, so the tool will report incompatibility and offer explicit actions without silently changing them.

**Evidence:** The user's requirements in the attached planning note and Unity's `RequireComponent`, `UnityEventTools`, and `InputSystemUIInputModule` documentation. This is a roadmap decision, not an implementation claim.

## 2026-11-08 — Phase 0: native uGUI target and optional input dependencies

**Decision:** The first translator target is native uGUI. Input System is not a required UIWeaver package dependency. UIWeaver will support input through compiled project/Unity components and serialized configuration, report detectable setup or missing-dependency problems in an organized way, and leave package installation, backend selection, and project-wide settings to the user. UIWeaver does not implement a replacement input system.

**Trade-off:** Package-agnostic integration keeps UIWeaver usable in varied projects, but diagnostics can only identify a missing package when project/catalog/document metadata connects the unresolved type or assembly to that dependency. Otherwise it must report the missing type and state that its origin is unknown. At the time of this decision, the prototype still referenced `InputSystemUIInputModule`; the Phase 4 implementation later removed that compile-time dependency.

**Phase 0 result:** Host/source inventory and representative forward-translator acceptance scope are recorded in `ROADMAP.md`. Reverse export and identity strategy remain deferred for stakeholder review. No Unity visual/interactive checks were run.

## 2026-11-08 — Phase 1: schema 4 document model draft

**Status:** Phase 1 design review complete; no parser or builder implementation authorized by this design entry.

**Proposed model:** One flat `objects` array with stable IDs and `parentId` references makes parent order independent of file order. Canvas is native metadata on a Canvas GameObject in the same object hierarchy. Each object carries full RectTransform data and ordered generic compiled Components with their own stable IDs. Component values use structured JSON and reserved stable asset, document-object, document-component, and named scene-reference tokens. Explicit events refer to component IDs and methods rather than arbitrary code.

**Trade-offs and limits:** This provides a single composable uGUI object model and reliable references to repeated component types, at the cost of a richer semantic validator beyond JSON Schema. The open object/component model is not a closed list of UI controls: compatible compiled user and third-party Components can be composed when their serialized setup is expressible. Naming a type does not guarantee package-specific prefab, custom inspector, editor-only setup, or custom serialization workflows; these must be diagnosed until an explicit adapter/capability exists. `GlobalObjectId`/sidecar identity for arbitrary existing UI remains deferred; named scene-reference tokens are for reviewed forward-build mappings only. Asset GUID/fileID references are stable across path moves but require Editor resolution. `[SerializeReference]`, custom serialization, and complete generic Unity property coverage require adapters and are not promised by the base schema. Requirements metadata helps diagnostics but never authorizes package installation.

**Artifacts:** `../Documentation~/DOCUMENT_FORMAT.md`, `../UIW.schema.json`, `../Examples/Schema4Draft.json`, and internal-only `AI_SKILL_DRAFT.md`. The example is not accepted by the current builder (which supports schema 1–3). The user delegated the schema review and accepted the behavior-preserving migration and open-component principles. The reviewed design is the Phase 2 target; implementation must surface incompatible findings before changing the contract.

## 2026-11-08 — Preserve Unity semantics during migration and event binding

**Decision:** Schema migrations only change document representation. They preserve hierarchy, serialized values, component order, references, and resulting Unity behavior when the new format can express them. Unsupported or ambiguous data produces a useful diagnostic and blocks the affected operation; migration must not silently reset/drop it or “improve” behavior. UnityEvent bindings explicitly distinguish dynamic event arguments from static void/object/int/float/string/bool calls and validate method/argument compatibility.

**Reasoning:** Users expect a translator/migrator to preserve the Unity setup they authored. Silent coercion or dropped listener arguments can produce a valid-looking UI that behaves differently. The static schema describes argument shape; the Unity Editor validator checks actual signatures and Unity-version support.

**Consequences:** Some documents will require a user to resolve unsupported custom serialization or package-specific setup before Build. The base format does not promise to instantiate every package's prefab or reproduce custom inspector workflows; add an explicit adapter/capability before claiming those workflows are supported.

## 2026-11-08 — Phase 2 read-only preflight and deletion safety

**Decision:** Add a read-only Editor analysis command that validates the currently implemented schema versions 1–3 and emits a deterministic proposed-operation report. It may describe additions, updates, required-component dependencies, and current EventSystem setup, but it never changes scene objects. Do not infer deletion from a UIW ID missing in the selected document.

**Reasoning:** The current scene marker stores only an element ID, not a document identity/ownership link. Treating every unmatched marker as belonging to the selected JSON could remove content generated from another document or content the user still wants. A deletion proposal needs an explicit ownership model first.

**Trade-offs and limits:** This checkpoint makes preflight usable against the current prototype, not the reviewed schema 4 draft. The analyzer reports that the existing builder still imposes Input System setup; removing that coupling and making setup user-selected remains required before the product can claim the accepted optional-input behavior. The current reflection binder is cached but does not yet expose a complete browsable field/tooltips catalog.

## 2026-11-06 — Audit baseline and first milestone proposal

**Status:** Audit baseline recorded; proposed first milestone has an initial implementation in `Runtime/`, `Editor/`, and `Examples/`.

**Observed context:** The host project is Unity 6000.3.16f1, URP 17.3.0, and UGUI 2.0.0. URP assets include PC and Mobile renderers. The enabled build scene is `Assets/Scenes/SampleScene.unity`. The designated `Assets/AZSoftStudio/UI Furnace Weaver` directory has no implementation source, assembly definitions, shaders, `.uiw` files, or product documentation. Packages include Input System 1.19.0, Test Framework 1.6.0, Timeline 1.8.12, Visual Scripting 1.9.11, AI Navigation 2.0.12, and Multiplayer Center 1.0.1, in addition to UGUI/URP and Unity modules. No direct UIWeaver overlap exists in the inspected source because no package source is present.

**Decision:** Use a small, explicit runtime/editor separation; do not introduce AI or animation dependencies into the document core. Keep UGUI as the runtime rendering backend and UI Toolkit for the Editor Build window. Use Unity's built-in `JsonUtility` for the initial schema to avoid a new serialization package dependency. Keep the UIW semantic document version separate from an integer `schemaVersion` so patch/minor/major content updates do not imply parser incompatibility. Use `.json` assets until a `.uiw` ScriptedImporter exists. The Build window uses `InputSystemUIInputModule` because the host project is configured for the new Input System only.

**Reasoning:** Unity requires runtime code to compile in player builds without `UnityEditor`. The product requirements prioritize native Unity UI and optional AI. The project already includes Input System 1.19.0 and configures new-input-only handling, making the legacy UGUI input module an incompatible choice for generated buttons.

**First milestone delivered as an initial implementation:** Define version 1 JSON shape with stable canvas/element IDs and a semantic document version; parse/serialize with `JsonUtility`; validate supported schema, unique IDs, hierarchy references/cycles, element types, colors, and sizes; expose `AZSoftStudio/UIWeaver/Build UI From Document` to create or update a native UGUI Canvas, Text, Button, CanvasScaler, GraphicRaycaster, and new-input EventSystem using IDs. `../Examples/MainMenu.json` contains a title and Play button. The Editor builder uses a single ID scan plus dictionary lookups; document validation walks the hierarchy in linear time. Project and document changes are recorded in standalone `../CHANGELOG.md`; JSON files do not embed change-log arrays. Theme, animation, procedural geometry, and AI remain out of scope.

## 2026-11-06 — Keep per-element IDs for now

**Status:** User requested postponing the proposed Canvas-level ID registry redesign.

**Decision:** Keep `UIWElementIdentity` on generated elements for this iteration. Do not change the ID storage architecture until the user reopens the discussion.

**Reasoning:** The component approach already exists and has a simple build-time lookup path. The registry alternative should be evaluated separately before replacing a working approach; no per-frame identity processing is performed by the current component.

## 2026-11-06 — Reference compiled scripts and configure serialized fields

**Decision:** Elements can list compiled runtime `MonoBehaviour` classes by namespace-qualified name, with explicit typed values for Unity-serialized field paths. Build a type index once per Editor domain, validate fields and values, and apply settings in the Editor Build action. JSON contains no executable source. A `scene` field kind resolves a project scene asset path to either a runtime string path or a `UIWSceneReference` value; the target must be enabled in Build Settings. The serializable `UIWSceneReference` runtime class stores only the path and has an Editor-only property drawer that presents a SceneAsset picker.

**Reasoning:** This supports user-authored behavior while keeping arbitrary code review/compilation in the normal Unity workflow and keeping runtime parsing independent of Editor APIs. `SceneAsset` belongs to `UnityEditor` and is unsuitable as a runtime script field. The supplied host currently has only `SampleScene` enabled, so the sample config uses that target.

**Consequences and limits:** The initial binder supports Unity-serialized public or `[SerializeField]` fields with the kinds documented in `../Documentation~/SCRIPT_BINDING.md`. Collection editing, arbitrary property setters, cross-element references, and uncompiled C# source are not supported. Reflection and `SerializedObject` configuration occur during the Editor Build command; configured components may have their own runtime costs.

**Consequences and open questions:** `JsonUtility` is intentionally limited to Unity-serializable data shapes; richer polymorphism or unknown-field diagnostics may require a deliberate schema/parser change later. The build path is Editor-only and has not yet been compiled or exercised in Unity. This does not establish a minimum supported Unity version beyond the currently observed host.

## 2026-11-06 — Showcase current schema without scene dependencies

**Decision:** Add a nested dashboard example using only the currently supported `Text` and `Button` element types. Demonstrate custom script configuration with a separate example `MonoBehaviour` that updates its own button label and color. Remove scene-loading configuration from the basic Main Menu example.

**Reasoning:** A showcase should be buildable without project-specific scenes or Build Settings setup. The current schema can demonstrate hierarchy, text, color, button generation, and typed script fields, but it does not yet describe panel/image primitives, themes, or animations. Colored buttons with text children are used as cards until those primitives are implemented.

**Consequences:** The example is functionally interactive, but its visual vocabulary reflects the schema's current limits. It does not imply that theme or animation systems are implemented.

## 2026-11-06 — Allow unlabeled decorative buttons

**Decision:** Add optional `hideLabel` to `UIWElement`, defaulting to false for existing documents. When true on a Button, the builder disables its generated Text graphic and validation no longer requires label text.

**Reasoning:** The dashboard uses a button's colored graphic as a background card. Requiring whitespace or a fake visible label makes validation fragile and yields poor generated UI. The optional flag keeps existing Button documents compatible while allowing decorative button graphics.

**Superseded:** The next schema update removes the label requirement entirely and adds a separate Sprite-backed `Image` element type, so decorative graphics no longer need to be modeled as Buttons.

## 2026-11-06 — Separate Button behavior, Image graphics, and label content

**Decision:** Permit empty Button text, add `Image` elements with required Sprite asset paths, and preflight those Sprite references before changing the active scene. Reset generated local transforms to identity on each build.

**Reasoning:** A Unity Button is an interaction component whose visual does not have to include text; its target graphic can provide the entire appearance. Decorative images belong in an Image element. Clear separation avoids rejecting valid icon-only controls. Sprite preflight catches broken paths before scene mutation. Resetting generated local transforms makes rebuilds deterministic even after manual scaling.

**Validation flexibility:** Require a positive font size only when text is rendered, accept zero-width/height layout elements, and allow any finite color components so callers can use HDR values where their rendering setup supports them. Non-finite values and negative dimensions remain invalid.

**Schema compatibility:** Sprite-backed Images require `schemaVersion: 2`. The parser continues to accept version 1 documents containing the existing Text and Button types; schema and content versions remain separate.

## 2026-11-06 — Open component model for third-party UI

**Decision:** Schema version 3 adds generic `Node` elements and `components` entries. Each entry names a concrete runtime Unity `Component`; the Editor Build path resolves, validates, attaches, and sets its serialized fields. Same-element and stable-ID references can connect serialized component fields. Existing `scripts` entries remain readable and are handled by the same binder. Text, Button, and Image remain convenience presets.

**Reasoning:** A commercial UI authoring tool cannot anticipate every third-party UI control in a closed element-type list. Unity UI controls and third-party widgets are components on GameObjects, so an open component reference lets documents use packages installed by each project without a UIWeaver adapter for every package.

**Trade-offs and limits:** The class must already compile into a player/runtime assembly and be addable as a Unity `Component`; JSON never compiles code. Only supported Unity-serialized field kinds can be set. Arbitrary method calls, Editor-only classes, references to pre-existing non-UI scene objects, runtime-only properties, and UnityEvent persistent-call graphs remain out of scope. Type discovery is cached and binding runs only during Build.

## 2026-11-09 — Review plan selection and dependency explanations

**Decision:** Keep named `buildGroup` values as review-only metadata. Groups start collapsed, expand on demand, and their checkbox selects or clears all proposed changes in that group. Provide a Select All action, while retaining individual selection for ungrouped changes. Show human-readable dependency names and reasons in the detail panel and when a selected change is missing a prerequisite.

**Reasoning:** Large generated UIs should be reviewed by meaningful sections without forcing users to scan every technical operation. A dependency should explain what Unity needs, which component requires it, and why it must be present before a related operation. Stable operation IDs remain in collapsed technical details for diagnostics.

**Phase boundary:** The current phase reviews a proposed plan only. Build remains disabled until Phase 4 implements safe application of the selected plan with Undo; exposing the older whole-document executor would bypass the user's reviewed selection.

## 2026-11-09 — Make review groups and dependencies visually navigable

**Decision:** Render group expand/collapse with Unity's native Foldout caret, distinguish group headers from their indented change rows, and show the primary element operation before generated requirement entries. Dependency details expose clickable links to the operation(s) that require the dependency; following one expands the group and focuses that operation.

**Reasoning:** A long flat list makes grouping hard to perceive, while an unlabeled dependency does not explain why it is present. Native foldout language, visual hierarchy, and bidirectional navigation make these relationships scannable and traceable without exposing IDs in the normal view.

## 2026-11-09 — Keep reviewed selections dependency-consistent

**Decision:** Separate bulk selection from search using a mixed-state Select All toggle and a Deselect All action. Selecting a proposed operation selects its prerequisites; deselecting it removes dependent operations and removes a prerequisite only when no other selected operation needs it. Keep selected-operation details in a visibly separated inspector-style region beneath the virtualized operation list.

**Reasoning:** Users should be able to select or omit a UI part without manually finding and reconciling dependency rows. Cascading keeps the review plan internally consistent while preserving shared support changes used by other selected parts. The mixed toggle communicates partial selection using a familiar control state.

## 2026-11-09 — Apply reviewed plans as a cancellable Undo transaction

**Decision:** Build only the current reviewed operation IDs. Reanalyze and compare the source/target plan immediately before scene mutation. Apply work incrementally through a temporary progress window inside one named Unity Undo group; cancellation or an operation exception reverts that build group. Create selected objects before applying parent relationships and attach all selected configured components before assigning serialized references. Do not save the scene automatically.

**Input boundary:** Do not select, add, disable, or configure an input backend implicitly. Report a missing EventSystem as information and let the project owner configure the input setup appropriate to their installed Unity packages. This removes the builder's compile-time dependency on the Input System package.

**Scope:** The first Phase 4 implementation applies the current schema 1–3 model. It does not claim support for layout/render-mode/multi-Canvas schema features that the active format cannot express yet; those remain roadmap work.

## 2026-11-09 — Keep advanced document capabilities inside Phase 4

**Decision:** Multiple root/nested Canvases, full RectTransform/layout data, and generic serialized UI component properties are Phase 4 translator requirements. The schema 4 design draft is the target contract; the current schema 1–3 executor is only a first vertical slice and does not close Phase 4. Implement the schema/migration and validation before connecting those fields to review and scene mutation.

**Reasoning:** The user correctly identified a gap between the accepted schema 4 plan and the narrow first executor. Leaving these capabilities vague until Phase 5 or 6 would defer core translator work and make the current prototype look more complete than it is. Phase 5 verifies broader input/package behavior; Phase 6 packages the AI skill after the schema/build contract stabilizes.

**Property boundary:** Any compiled runtime Component is eligible when its serialized field types have a supported value adapter. This is broader than a closed UI control list, but it does not mean arbitrary C# properties/methods, custom serializers, or every third-party prefab workflow is automatically expressible. Add project-aware type/field/enum discovery during Phase 4 so AI can author supported values from real project data.

## 2026-12-07 — Use one hierarchy-first change review

**Decision:** Present the document hierarchy and planned scene changes in one virtualized Unity-style tree. An object's checkbox includes or omits its own planned operations and those of its descendants; parent rows report aggregate partial selection. Keep named build groups available in a separate compact selector. Selecting an object shows a read-only Inspector-style preview; built-in UGUI component previews do not have independent toggles. Configured custom components show only their Unity icon, name, and existing operation toggle; UIWeaver does not invoke custom Inspector code or expose custom fields in this preview.

**Reasoning:** The hierarchy shows where changes will land, while object-level selection reduces the effort of reviewing large UIs. Reusing the existing operation IDs, dependency rules, and build executor keeps this bounded to presentation and avoids changing scene behavior as part of a UX redesign.

**Verification boundary:** Source implementation is recorded, but Unity compile, rendered layout, selection behavior, and resize checks remain pending manual review in the Editor.

## 2026-12-07 — Give hierarchy review and Inspector separate resizable panes

**Decision:** Place the hierarchy and read-only preview in UI Toolkit `TwoPaneSplitView`. Use side-by-side panes when the available width is comfortable and stack them when the window is narrow. Give each orientation its own persisted divider position, independently scroll long Inspector details, and keep the Build footer outside the review scroll region. Do not force the default or minimum window size larger to compensate for a cramped layout.

**Reasoning:** A bounded split gives the tree a real viewport even when most branches are collapsed. Side-by-side panes use wide windows well; stacked panes preserve readable content when the tool is docked into a narrow Editor region. Inspector preview rows should show values or specific document state, not generic explanations of normal Unity behavior.

**Verification boundary:** Split switching, persistence, docking, narrow/short-window behavior, and visual spacing must still be checked in the Unity Editor.

## 2026-12-07 — Let the Inspector pane use remaining review space

**Decision:** In `TwoPaneSplitView`, the hierarchy is the fixed pane with a minimum width/height and no maximum; the Inspector is the flexible pane with its own minimum. Status and dependency help stay above the split, so the two panes extend to the bottom of the review workspace, just above the fixed Build footer. Required components, required changes, and dependents are collapsed-by-default, icon-bearing Inspector foldouts.

**Reasoning:** Users need a usable lower bound while retaining control to enlarge the hierarchy. The Inspector should take whatever space remains and scroll its contents, rather than being sized to its content or held to a matching fixed size.

**Verification boundary:** Divider drag bounds, pane fill, foldout state/contents, and docked/narrow layouts remain pending manual Unity Editor review.
