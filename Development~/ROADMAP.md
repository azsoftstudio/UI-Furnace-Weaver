# UIWeaver Roadmap

**Purpose:** Durable, phase-by-phase plan for development across sessions. Work proceeds one phase at a time. The user chooses when to start the next phase; do not implement later phases opportunistically.

**Product boundary:** UIWeaver translates AI-authored JSON into native Unity UI. AI authoring is external and optional. A person reviews the proposed changes and explicitly builds them. UIWeaver does not replace Unity's UI, input, or component systems. Documents reference project code and assets; JSON never embeds executable C#.

**Current state (documentation audit, 2026-12-06):** The runtime parses, preserves, serializes, and performs initial structural validation of schema 4, but the review planner and scene builder still accept schema 1–3 only. The working builder remains the initial vertical slice: selected Text/Button/Image/Node content and compiled components on one Screen Space Overlay Canvas with centered anchors, applied through a reviewed progress window with revalidation, cancellation, and Undo rollback. Full schema 4 semantic/reference validation, migration, review-plan integration, arbitrary RectTransforms, multiple/nested Canvases, layout, generic property coverage, and event execution remain incomplete. Unity Editor compilation and user-operated build, Undo, cancellation, and visual checks remain unverified where noted in the phase gates.

**Host compatibility observed (not a package support promise):** Unity 6000.3.16f1, URP 17.3.0, UGUI 2.0.0, Input System 1.19.0; the project Active Input Handling is set to Input System (New). At the original audit the builder imported `InputSystemUIInputModule`; the Phase 4 first slice has since removed that compile-time dependency. **Accepted Phase 0 direction:** Input System is not a required UIWeaver package dependency. UIWeaver should support project-selected input integrations through Unity components/configuration and report detectable missing/incompatible dependencies; it must not install packages, select a backend, or change project-wide settings for the user.

**Long-term workflow direction:** Support both **AI → UIW document → Unity UI** and **existing Unity UI → UIW document → AI edits → reviewed Unity changes**. **Near-term priority:** stabilize the forward JSON-to-Unity translator first. Reverse export, round-trip sync, and the identity-strategy decision are parked for a stakeholder discussion after the core translator is stable.

## Forward translator target — the stable foundation

The first product milestone is a dependable translator from an AI-authored UIW document into native uGUI. The document must describe the intended Unity object hierarchy, component composition, serialized settings, references, events, and Canvas/responsive-layout configuration. The user remains in control: analysis and preview are read-only, and only an explicitly reviewed Build selection may change the scene.

“Flexible” means UIWeaver does not maintain a closed catalog of permitted UI controls. The base path must compose ordinary GameObjects with any compatible, already-compiled runtime Components and configure the Unity-serialized values that the document format can represent. Common controls may have optional authoring conveniences, but those conveniences must expand to the same generic object/component model and must not be required. Canvas, CanvasScaler, RectTransform, nested/multiple Canvas, layout, masking, raycaster, and supported input-related configuration must be represented as ordinary, explicit document intent rather than hidden builder defaults.

This is not a promise of literally unlimited C# behavior. JSON cannot safely invent or compile arbitrary scripts, call arbitrary methods, or reproduce a package's custom prefab/editor setup without project code or a defined adapter. The practical completeness target is: cover Unity's supported serialized-property surface through typed values and references; add explicit adapters for serialization/workflows the generic Unity API cannot express; and report unsupported types or workflows before scene mutation. Never claim success while silently dropping a requested setting.

### Ordered completion path

1. **Lock the executable contract (Phase 4A):** make schema 4 the canonical forward model, document defaults/omission and update semantics, define explicit add/update/remove behavior, and migrate schemas 1–3 without changing represented Unity behavior. Resolve remaining identity/ownership details needed for safe updates without taking on arbitrary-scene export.
2. **Validate the whole intent (Phase 4A–4B):** enforce schema and semantic rules, resolve object/component/asset/scene references and package/type requirements, detect dependency/conflict problems, and build a deterministic operation plan. Keep parsing/validation bounded for large documents and give errors with object/component/property context.
3. **Translate Unity's configurable surface (Phase 4C–4D):** apply hierarchy and sibling order, full RectTransforms, multiple/nested Canvas configuration, CanvasScaler modes and settings, supported layout/masking/raycaster components, arbitrary compiled Components, serialized properties, references, and persistent event bindings. Type/field discovery should come from the installed project, not AI guesses or a hardcoded control list.
4. **Make application safe and reviewable (Phase 4B–4E):** show meaningful object/group summaries plus property-level before/after details; support user selection without hidden additions; revalidate immediately before mutation; apply in deterministic dependency order with Undo, cancellation, and recovery; preserve unselected content and existing listeners unless a specific selected operation says otherwise.
5. **Prove stability in the supported Unity range (Phases 4E, 5, and 7):** exercise representative responsive, multi-Canvas, nested, layout-driven, custom-component, third-party, input, missing-reference, repeated-build, partial-selection, and failure/recovery cases. Measure large-document analysis/build and real Canvas costs before making performance claims. User-operated Unity Editor checks remain manual and must be reported as such.
6. **Release the AI authoring skill only against the stable contract (Phase 6):** teach it to inspect project component/field catalogs, use valid references and settings, and produce documents UIWeaver can actually validate. Keep Build user-controlled.

**Exit gate before reverse work:** forward documents parse, round-trip serialize, validate, migrate, produce an understandable deterministic review, and build correctly with Undo/rebuild behavior in the declared support matrix; unsupported workflows are explicit. Only after this gate should the team decide how to export existing UIs, map identity, and apply scoped AI patches. Reverse direction is not part of the current implementation sequence.

## Product principles

1. **Review before mutation.** Every intended scene change is visible in the Editor before Build.
2. **User controls each change.** Users select which additions, updates, field assignments, event bindings, and optional setup actions to apply. Only selected operations are applied. Unselected operations are omitted from this build; they do not implicitly delete existing content.
3. **No silent project changes.** Never switch project input settings, install packages, replace listeners, or create managers without explicitly listing the action and receiving the user's opt-in.
4. **Unity remains authoritative.** Generate ordinary GameObjects, RectTransforms, Canvases, and compiled Components. Preserve Unity's native layout, Canvas, input, masking, clipping, and event behavior.
5. **Broad composability.** Do not restrict authors to a short list of built-in controls. Support compiled runtime Components and provide a prefab/adapter path when a package needs more than components on one object.
6. **Fail clearly, preserve work.** Invalid selected changes must not partially mutate the scene. Warnings explain tradeoffs and let the user decide when the configuration is valid.
7. **Performance is measured.** Cache discovery; avoid per-frame document processing; profile before claiming an optimization.
8. **Manual checks stay manual.** Do not use commands or automation as a substitute for checks requiring a person to operate or visually inspect Unity. Finish independent code/static work, then ask the user to run those checks.

## Deferred stakeholder topic: stable identity and round-trip synchronization

No identity strategy is selected. Keep the options below for the stakeholder meeting; do not let this decision block stabilization of the forward translator. Revisit before implementing export from arbitrary existing UI or bidirectional synchronization. UIW document IDs and Unity's object identity solve different problems: the document ID is the translator's stable logical key; a Unity Editor object ID locates a concrete scene/prefab object.

| Strategy | Strengths | Limitations | Possible role |
|---|---|---|---|
| **Marker component on each UIW-owned object** | Direct, simple lookup; UIW ID travels with the object through ordinary scene saves; easy for generated objects to retain IDs. | Adds a component to every marked object; appears in the hierarchy/Inspector unless hidden; part of serialized scene/player content unless specially handled. Editor-only MonoBehaviours can become missing scripts in player content, so do not use that shortcut. | Reliable option for generated content if the marker's runtime/component cost and visibility are accepted. |
| **Unity `GlobalObjectId` in an Editor-side manifest** | Avoids adding a marker component; Unity supplies persistent Editor identifiers for scene and asset objects. | Editor-only, requires a saved scene, scene object IDs change when moved to another scene, and resolution requires the scene to be loaded. The mapping needs repair if an object is deleted/recreated or a reference becomes stale. | Candidate for associating existing hand-authored UI with stable UIW IDs without adding components. |
| **Sidecar sync manifest** (UIW ID ↔ GlobalObjectId plus document/scene identity and sync baseline) | Keeps bookkeeping outside the generated UI; can map both imported existing objects and UIW-created objects; can support conflict detection. | Adds a companion file that must move/rename/version with the scene/document; needs recovery/remapping UX and careful multi-scene/prefab handling. | Candidate hybrid with explicit remapping when Unity identity changes. |
| **Hierarchy path/name/component signature** | No scene marker or manifest setup; can be generated for export and can help suggest matches. | Names can duplicate; reparenting, reordering, renaming, or changing components makes it ambiguous or wrong. | Matching hint only; never silently use as the sole durable identity for updates/deletes. |
| **User-selected manual mapping** | Explicit and understandable; works when automatic matching is uncertain or a scene is unsaved. | Costs user time on large interfaces. | Fallback for ambiguous/lost mappings and deliberate remapping. |

**Initial candidate for stakeholder discussion (not a decision):** Keep stable logical IDs in the UIW document and use an Editor-side sidecar mapping to Unity `GlobalObjectId` for existing scene objects. Use hierarchy/name/component signatures only to suggest remaps; let the user confirm ambiguous matches. Compare this with marker components for UIW-generated objects before choosing. A hybrid may be appropriate, but avoid two competing sources of truth.

### Round-trip behavior proposal — deferred

1. User selects a Canvas or UI root and chooses **Export UI to UIW**. Export is read-only unless the user explicitly chooses an identity/manifest operation.
2. Export captures supported hierarchy, Canvas settings, RectTransforms, component types and supported serialized properties, object/asset references, and event connections. Unsupported/opaque properties are reported; export must not pretend to be lossless when it is not.
3. UIWeaver writes a UIW document and, if the chosen identity approach requires it, a separate sync manifest containing object mapping and the last-synced baseline.
4. The AI edits the document. UIWeaver compares the edited document with the last-synced baseline and the current scene, then prepares per-operation changes. It edits existing objects by resolved identity; it does not destroy/recreate the entire hierarchy to apply a small change.
5. If both the AI document and the Unity scene changed the same property since the baseline, show a conflict with base, scene, and document values. Let the user choose a value or keep the scene/document value; do not silently overwrite either.
6. The user reviews/selects each operation and applies the chosen operations using the normal Build/progress/Undo workflow.

For a three-way comparison: when only the document differs from the baseline, propose the document value; when only the scene differs, preserve the scene value; when both differ to different values, request conflict resolution. Deletion is particularly sensitive: propose deletion only for objects known to be UIW-owned/mapped, show dependents, and require explicit selection.

### AI workflows proposal — deferred beyond translator stability

#### A. Improve a UI that was created outside UIWeaver

1. User selects a Canvas/root in the Hierarchy and requests a read-only export/context package. The package describes hierarchy, layout, Canvas/scaler, component types and supported serialized properties, references, and known limitations. Include a Game view screenshot at the intended aspect ratio when visual design feedback is wanted; JSON alone cannot communicate the rendered appearance reliably.
2. UIWeaver does not attach ID components just to export. The export includes logical IDs and a mapping manifest using the identity strategy selected after stakeholder review. If a scene is unsaved or mappings are ambiguous, ask the user to save/remap/confirm instead of guessing.
3. The AI can first return recommendations, or—when asked to make changes—return a focused change proposal. The external AI skill only sees project/scene context that the user or integration actually provides; UIWeaver does not currently send scene data directly to an AI service.
4. The Editor resolves the proposal to actual objects and shows per-object/property changes, conflicts, and unsupported settings. The user selects operations, then Build applies those operations to the existing objects.

#### B. Make a small edit to a UIW-managed UI

1. Give the AI the current document (or a compact hierarchy/component index plus the relevant subtree), the user's request, and the current project component catalog.
2. For a focused request, prefer a small **ID-addressed patch** over rewriting the entire document. A patch candidate contains the target document identity and base revision/hash plus explicit operations such as add object, set RectTransform property, set component field, add event binding, or explicitly remove an object/component. Target objects by stable UIW ID, never by array position or display name alone.
3. UIWeaver validates patch preconditions against the current document. If the document or scene changed after the AI received context, mark the patch stale and show conflicts; do not apply it blindly.
4. Show the patch as a normal granular build plan. The user can select individual operations; only selected operations are applied, and the merged full document remains the canonical source after acceptance.

A full document response is appropriate for a new UI, an explicit full replacement, or a major redesign the user asks for. Even then, compare it with the current UI and show an object/property diff instead of deleting and recreating everything by default. The ID-addressed patch format is a proposal for stakeholder review after the translator is stable, not an existing format commitment.

#### C. Work on a very large UI

- Give the AI a compact index first: canvases, hierarchy paths for display only, stable IDs, component summaries, and cross-references. Then provide only the selected Canvas/panel/subtree and any referenced controls needed for the requested change.
- Keep patches scoped to a Canvas or panel, with cross-panel references listed explicitly. Validate each patch locally for fast feedback, then validate the whole document/reference graph before Build.
- Batch large initial generation into named sections with stable ID namespaces, then merge and validate the assembled document. Do not force users to load one huge JSON blob into every AI turn.
- Consider reusable prefab references or separately managed fragments only after real project examples demonstrate that targeted subtrees and patches are insufficient. Splitting a document into many linked files adds reference, version, and conflict complexity and is not a default solution.
- Large UI exports and patch review must remain bounded and searchable; never silently omit properties because context limits were reached. Report exactly what the AI was shown and what was not included.

Unity's `GlobalObjectId` is stable across editing sessions for saved scene/asset objects, but is Editor-only; scene IDs change if objects move to another scene, and scene object IDs cannot be resolved unless that scene is loaded. Unity's `EditorJsonUtility` can serialize Editor object properties, but references to objects within scenes are not serialized by it. Therefore a generic call to Unity's JSON serializer is not a sufficient UI exporter; use a controlled property/reference model with explicit limitations and adapters.

## Intended Editor workflow

The Unity menu path is **`Tools/UI Weaver`**. Do not put the vendor/brand name in the menu path.

1. **Choose document and target.** Select/open a JSON document and choose the target scene/context. Show the document's schema and content versions.
2. **Inspect project context (read-only).** Discover compiled runtime components, serialized fields, component requirements, available assets, Unity/package versions, and the active scene's EventSystem/input setup. Offer an exportable catalog for the external AI skill. This step does not add or change project assets/settings.
3. **Validate and plan.** Parse and validate the document, resolve references, compare it with UIWeaver-owned scene objects, and prepare a deterministic list of proposed operations before scene mutation.
4. **Review and select.** Present a searchable hierarchy/tree and a change list organized by author-named build groups, then by object and component. Each action uses a plain-language label; stable IDs and low-level serialized details stay under an optional technical-details section. Users select a named group or individual ungrouped changes. Show errors and warnings inline and provide a preview of the resulting hierarchy/layout where available.
5. **Check dependencies and selection.** Show dependencies Unity will add through `[RequireComponent]` and explicit cross-object/asset dependencies. If a user deselects a required operation, identify which selected operations become invalid and let them deselect those too or restore the dependency. Never silently re-add a deselected operation.
6. **Build selected changes.** The Build button applies exactly the valid reviewed selection. Use Unity Undo. On failure, restore the pre-build state as far as the Unity Editor API permits and report the failing operation. Summarize what was applied and which operations were unselected.

### Selection and ownership rules

- **Unselected means leave as-is.** Do not apply the proposed operation, and do not interpret an unselected component/field as a request to remove or reset it.
- **Deletion is a separate explicit operation.** Show removed objects/components individually, explain dependent references, and require a deliberate selection. Never delete unrelated scene content.
- **Updates use stable UIW IDs.** Show before/after values for changed properties. User-authored scene objects not owned by this document are references/targets and must not be rewritten unless an explicit operation names them.
- **Generated listeners are separately selectable.** Preserve existing persistent listeners by default; never clear an event's listener list wholesale. Avoid duplicate UIWeaver listeners on repeated builds.
- **Input setup is user-selected.** UIWeaver supports input integrations through available Unity components and serialized configuration; it does not choose a backend, install packages, or change project settings. If setup is missing/conflicting, report it and let the user decide whether to make a separately reviewed scene change.
- Keep the review visible without forcing a modal confirmation for every low-risk property. High-impact scene/project operations require clear opt-in. The final Build action is always explicit.

## Phased implementation

Each phase has a clear deliverable and exit review. Stop after the phase and report its result; wait for the user to choose the next phase. Do not jump ahead or bundle unrelated phases.

### Phase 0 — Baseline and product contract

**Deliverable:** Agreed scope, supported Unity/package range, current implementation inventory, and acceptance examples for the forward translator.

**Audit findings recorded 2026-11-08:** The package source currently consists of `Runtime/`, `Editor/`, and `Examples/` files; schema 1–3 parsing/validation; a UI Toolkit Editor Build window; and an Editor binder for a limited set of serialized fields. There are no `.asmdef` files or `.uiw` importer in this package directory. Examples include MainMenu (legacy), Ningem, and a 37-element schema-3 ComplexDashboard. Existing logs say source compilation checks were run, but the UI has not yet been built and visually/interaction-tested through Unity. At audit time, the Build menu attribute used `AZSoftStudio/UIWeaver/Build UI From Document`; Phase 2 moved it to the agreed `Tools/UI Weaver/Build UI From Document` path. These are baseline observations; this phase does not change implementation.

- Audit actual source and package versions; reconcile stale audit notes in project instructions with the files that now exist.
- Record host-only compatibility facts separately from the eventual product support matrix. Do not infer support for all Unity versions from one host project.
- **Accepted:** Input System is not required. Keep input backend choice with the user; make integrations component/configuration-driven and diagnose detectable missing dependencies. At the Phase 0 audit the source imported Input System directly; the Phase 4 first slice has since removed that compile-time coupling.
- **Accepted:** The first translation target is native uGUI. UI Toolkit and IMGUI generation are outside the first translator backend; generic component support must not be described as universal support for every UI framework.
- Define ownership, selection, deletion, event, dependency, project-setting, and failure/Undo behavior from the principles above.
- Focus initial scope on AI-authored JSON becoming correctly generated native uGUI through the user's reviewed Build action.
- Park arbitrary existing-UI export, AI patching, round-trip sync, and the object identity strategy for the stakeholder meeting after the forward translator stability gate.
- Confirm representative acceptance examples: (1) existing simple title + labeled and icon-only buttons; (2) nested responsive HUD with separate static/dynamic canvases; (3) layout-driven scrollable panel with clipping; (4) world-space panel; (5) compiled custom component with configured field and object reference; (6) event binding; and (7) third-party widget/prefab when an actual supported package is available. Clearly label package-specific cases as unverified when the dependency is absent.
- Keep themes, a custom animation engine, custom graphics engine, AI service integration, and automatic code generation out of the core path unless a later user-approved phase needs them.

**Phase 0 status: complete (scope accepted 2026-11-08).** Source/package inventory, forward-translator boundary, acceptance examples, and input dependency policy are documented. No manual Unity checks were run; those are reserved for user operation as required.

**Accepted scope:** First deliverable is a stable, user-reviewed forward translator for native uGUI, with generic compiled Component support where serialized configuration is sufficient. The object/component model is open-ended rather than a closed UI control catalog. UI Toolkit/IMGUI generation, arbitrary existing-UI export, round-trip synchronization, and automatic reproduction of every package-specific prefab/editor workflow are outside the initial deliverable. When a component or package setup cannot be represented, the translator must diagnose that limitation rather than silently producing a behaviorally different result. Progress UI, cancellation, per-operation selection, explicit events, responsive layout, Canvas organization, and organized dependency diagnostics remain part of the planned translator workflow.

**Exit review: passed.** User accepted native uGUI as the initial translation target and confirmed input packages are optional/user-selected. No reverse-export architecture is selected in this phase.

### Phase 1 — Document schema and compatibility

**Deliverable:** Formal, documented JSON schema and migration rules before builder changes.

**Design draft added 2026-11-08:** `../Documentation~/DOCUMENT_FORMAT.md`, `../UIW.schema.json`, `../Examples/Schema4Draft.json`, and `AI_SKILL_DRAFT.md`. Schema 4 is proposed only; the current parser still supports 1–3. The review added explicit open-component scope, truthful limits for prefab/custom serialization workflows, behavior-preserving migration rules, and UnityEvent argument modes. The user delegated the schema review and accepted the principle that migration should preserve Unity behavior; the remaining detailed contract is recorded below. The addition is recorded in `../CHANGELOG.md` as a design draft, not a runtime feature.

**Phase 1 status:** Design review complete; schema 4 draft is ready as the Phase 2 implementation target, subject to implementation findings being brought back before any incompatible redesign. The example remains design-only; the current parser still supports 1–3. PowerShell `Test-Json` passed the example and valid dynamic/static event shapes, and rejected a static integer event with its required argument omitted. JSON syntax parsing also passed. No UI builder/parser implementation or Unity visual check was performed.

- Model multiple named Canvases and ordinary nested GameObjects with document-wide stable IDs and deterministic sibling order.
- Represent Canvas render mode/settings, CanvasScaler, camera/display/sorting fields, and raycaster components without forcing one configuration on all projects.
- Represent full RectTransform anchors, pivot, anchored position, size or offsets, rotation, and scale. Define clear defaults and prevent conflicting size representations.
- Represent ordered arbitrary compiled Components with stable component IDs, structured typed serialized values, asset references, named scene-reference tokens, component/object references, and explicit event bindings.
- Specify exportable property kinds, reference serialization, opaque/unsupported property behavior, and how UIW IDs map back to existing scene/prefab objects.
- Use an open object + compiled Component composition model so built-in, user, and third-party controls do not require a UIWeaver preset. Treat prefab-only or custom-serializer workflows as capability gaps that need a later explicit design/adapter; report them rather than promising automatic support.
- Keep this phase focused on authoring/build documents. Record reverse-export needs as future constraints, but do not expand the first schema milestone to solve arbitrary scene serialization.
- Prefer JSON-native numbers, arrays, and objects over comma-delimited scalar strings. Define a stable asset reference (GUID-based where viable) and readable diagnostics.
- Keep `schemaVersion` for document-format compatibility and the document `version` for content revision. Define migrations from current schema versions 1–3; choose the next schema number only after the schema change is reviewed.
- Publish a formal schema artifact, examples, and field documentation usable by validators and AI skills. Unknown fields must not be silently reported as successfully applied.
- Start a small internal draft of the AI skill's schema instructions and authoring examples in this phase. Use it to check whether an AI can produce valid, readable documents; treat the draft as development material, not a supported installable release.

**Reviewed design contract:** Keep document, component, and event IDs; use named scene-reference tokens resolved through a reviewed Editor mapping; reject unknown schema fields; keep `.json` until a `.uiw` ScriptedImporter exists. Migrations are in-memory and representation-only: preserve hierarchy, values, component order, references, and Unity behavior when expressible; emit diagnostics and block affected operations when equivalence cannot be established. Empty Button labels remain valid. UnityEvent binding must declare/validate dynamic or static argument mode. Generic Components are open-ended, but naming an arbitrary type does not imply package-specific prefab or serializer workflows are automatically supported.

**Exit review: complete 2026-11-08.** User said the behavior-preserving migration principle and open-component approach were reasonable and asked to continue. Schema artifacts are ready for Phase 2 implementation. Do not begin Phase 2 until the user explicitly starts it. Any implementation-discovered incompatibility or migration ambiguity must be brought back for review before changing this contract.

### Phase 2 — Project discovery, validation, and build plan

**Deliverable:** Read-only preflight that produces precise diagnostics and a deterministic proposed-change list.

**Implementation checkpoint (2026-11-08):** Added `Editor/UIWPreflight.cs` and a read-only **Tools → UI Weaver → Analyze Selected Document** window. It validates currently implemented schema versions 1–3, reuses cached component type/field resolution, checks asset/component values and `RequireComponent` dependencies, detects duplicate scene identities, and reports Canvas/EventSystem/element operations with stable IDs and dependencies. Scene traversal is limited to the selected scene hierarchy. The report stays in the window and error cards have copy actions; analysis does not write to the Console or mutate the scene. `../Examples/README.md` documents the workflow.

**Known boundaries at the Phase 2 checkpoint (historical):** At that checkpoint, the analyzer accepted schema 1–3 and the reviewed schema 4 design was not implemented. Later work added schema 4 parsing/serialization and initial structural validation, but not schema 4 build support. The first Phase 4 executor removed automatic Input System setup. Identity markers still have no document ownership key, so preflight does not infer deletion of unmatched marked objects. Serialized field checking still needs a browsable project-wide field/tooltips catalog.

- Build/cache a qualified type and serialized-field catalog for compiled runtime Components. Include field paths/types, enum values, tooltips/docs, `[RequireComponent]`, and relevant package/asset context where discoverable. Use that catalog to support arbitrary compatible components without a closed control list; report package workflows that require prefab instantiation or custom serialization not yet supported.
- Validate JSON, versions, IDs, hierarchy/cycles, Canvas constraints, field values/types, assets, references, method/event signatures, required components, and detectable input/package compatibility.
- Organize package/component diagnostics: identify unresolved referenced types and assemblies, correlate them to package/assembly requirements when metadata is available, and state clearly when a missing dependency cannot be identified from project data. Do not infer that every arbitrary input package is installed or required.
- Inspect `RequireComponent` as a same-object dependency only. Resolve explicit object/asset dependencies; report dependencies that cannot be inferred instead of creating managers or guessing.
- Compare document intent against ID-matched scene objects and produce granular add/update operations with before/after details. Do not infer deletions until scene identities can be attributed to a specific document.
- For the initial translator, resolve generated objects by existing UIW IDs and report missing/duplicate IDs; do not generalize that mechanism to arbitrary scene UI in this phase.
- Mark dependency relationships in the plan so the UI can explain when a selected operation depends on an unselected operation.
- Do not mutate scene/project assets/settings during discovery or validation.
- Use the internal skill draft to generate representative valid/invalid documents and identify confusing schema rules or error messages. Keep improving the draft with each schema/workflow change.

**Exit review:** User runs the analyzer on a valid document and confirms the report is deterministic and the scene remains unchanged. Invalid, missing-reference, and dependency diagnostics need Unity Editor confirmation before the phase closes. Schema 4 parsing/migration and a project-wide field catalog remain explicit follow-up work; do not imply this checkpoint supports schema 4. Scene rebuild behavior remains a user-run Unity Editor check in Phase 4.

### Phase 3 — Review and selection UX

**Deliverable:** Dockable **`Tools/UI Weaver`** Editor window that lets users inspect and select a build plan before anything is applied.

- Consolidate document selection, Analyze, review/selection, and the eventual Build action in one persistent window opened through **Tools → UI Weaver → Document Builder**. Remove separate persistent Analysis/Build windows once their workflows are integrated; retain only the temporary progress window during Phase 4 execution.
- Guide the user through visible states: choose a document, Analyze (read-only), review/select changes, then Build. Explain in the empty state that Analyze makes no scene changes, and explain why Build is disabled when validation or selection is invalid.
- Implement document picker, target context, validation status, hierarchy/tree, change list, and inline error/warning details.
- Follow modern Unity Editor UI Toolkit conventions and the active Editor theme. Keep large operation/component lists collapsed until requested, virtualize long lists, and show full details for the selected row rather than instantiating every detail card up front.
- Support optional `buildGroup` labels on UI elements for selection-only organization. All operations belonging to those elements, including configured components, appear under the label. When the label is omitted, show the object's setup and each configured component as individual selectable changes. Keep Canvas/input setup in a clearly named tool-owned group.
- Provide selection for author-named groups and individual operations. Do not present global Select All/Select None or grouping by technical operation kind as the primary workflow.
- Use plain-language operation titles and summaries (for example, "Add Button: Play" and "Configure UIWDemoActionButton on Play"). Hide stable IDs and raw serialized plans under an opt-in Technical details foldout.
- Use non-destructive defaults: selecting an update applies it; deselecting it preserves the scene value. Deletions are explicit operations, never inferred from an unchecked item.
- Display dependency/selection conflicts and explain how to repair the selection. In Phase 4, disable Build when the selected subset is invalid; during Phase 3 the action stays disabled because scene mutation is not yet connected.
- Show a concise final summary of additions, updates, explicitly selected removals, unchanged content, unselected operations, event bindings, and scene-level setup before Build.
- Provide responsive preview controls for aspect ratio/orientation when feasible; clearly separate preview from actual Game View/device testing.
- Ensure every proposed mutation is reviewable; no hidden automatic cleanup or input/project setting changes.
- Have the draft skill explain this exact review and selection workflow, then check whether its generated instructions lead to safe, understandable user choices.
- Keep scene mutation disconnected in this phase; the review window may show a disabled Build action that clearly identifies it as a later phase.

**Phase 3 review checkpoint (historical):** The unified review workflow was later connected to scene mutation in Phase 4. Its original disabled-Build/read-only state is not the current workflow. Subsequent scene/build verification belongs to the Phase 4 gates below; Unity visual/interaction checks remain user-run.

**Implementation checkpoint (2026-11-09):** The main entry is **Tools → UI Weaver → Document Builder**; Choose/Analyze and Review share one window, and the legacy whole-document Build menu path is hidden so it cannot bypass selection. The window has a collapsed, virtualized hierarchy/groups, individually selectable changes, dependency feedback, plain-language summaries, and technical IDs under an opt-in foldout. The first reviewed-plan executor was subsequently added as the initial Phase 4 slice below. Later UX redesign remains open; Unity visual/interaction review is user-run.

### Phase 3 follow-up — Unified hierarchy and change review

**Recommendation:** Do this as the next bounded Editor UX slice before continuing the larger schema 4 translator work. It improves the core review workflow without changing the UIW file format or scene-build semantics. It is smaller than the translator work, but it is not just moving two foldouts: selection, dependencies, and details must stay connected to the correct GameObjects.

**Design:** Replace the separate **Scene changes** and **UI hierarchy** sections with one primary **UI hierarchy and changes** tree. Show GameObjects in actual parent/child order, with Unity-style icons and disclosure controls. Each object's row shows its planned Add/Update state and checked/partial/unchecked state; toggling an object includes or omits its own planned changes and those of its descendants, while parent rows show aggregate partial state. Selecting an object opens a read-only Inspector-style preview with its Rect Transform, built-in UGUI components, configured component names, and related dependencies. Custom scripts get a component checkbox, icon, and name only; do not invoke custom Inspectors or expose their fields in this preview. Built-in UGUI components are descriptive preview rows and do not get separate toggles in this slice.

- Keep `buildGroup` usable for cross-hierarchy selection through a separate compact group selector/filter. Do not insert duplicate virtual group nodes into the actual hierarchy or move objects away from their real parents.
- Keep the mixed-state Select All control separate from search. Dependency selection stays automatic only through the existing explicit, visible selection rules; the tree must show which related operations changed selection.
- Show concise change badges/summaries in the tree; keep raw IDs and technical data collapsed. Keep issue details conditional on there being issues, the tree virtualized, scrolling bounded, and Build visible in the fixed footer.
- Keep the initial slice read-only until Build is clicked and preserve current revalidation, Undo, cancellation, and selection behavior. Do not alter schema parsing, operation meaning, document tables, or build execution while restructuring the view.
- A temporary rendered UI **Preview** is a separate follow-up after the unified review tree works. The preview must use the same analyzed document/plan and must not mutate the active Scene; do not mix preview generation into this layout-only slice.

**Acceptance:** A user can follow a proposed change from the hierarchy object to its component/property details without hunting between sections; parent/child relationships remain clear; group selection works across different parents; partial selection is visible on ancestors; dependency reasons and links stay understandable; and the window remains usable with large documents and narrow/short layouts. Unity Editor visual and interaction checks are user-run.

**Status (2026-12-09):** Source implementation is in `Editor/UIWPreflightWindow.cs`. The former separate hierarchy/change lists are presented as one virtualized hierarchy with object inclusion state, a compact build-group menu, search, and a read-only Inspector preview. The hierarchy and preview use an Editor `TwoPaneSplitView`: side by side when wide, stacked when narrow, each with a separately persisted divider position. The fixed hierarchy pane has a minimum dimension and no maximum; the Inspector takes the remaining space, and both fill down to the fixed Build footer. Selection/dependency status sits above the split. Required components, required changes, and dependents are collapsed-by-default icon foldouts. Inspector rows show available document/build values and avoid generic Unity-behavior filler. Sprite references are named, clickable Project-window pings; built-in UGUI colors show swatches and exact values; component headers use resolved type thumbnails where available. Picker scans, row rendering, stale Sprite use, pre-build preparation, and progress-window cleanup now isolate several common broken-reference/exception paths. Invalid-ID objects are omitted from the preview while errors remain visible. Custom compiled component rows expose the existing per-component operation toggle; built-in UGUI preview components stay read-only. Parser, schema, operation planning, dependency resolution, and Build execution behavior were not changed. Unity compilation and visual/interaction acceptance checks are pending user review.

### Phase 4 — Reliable native uGUI translator

**Deliverable:** Apply a reviewed selection to the scene deterministically and undoably.

**Phase 4 is active and incomplete.** The current schema 1–3 executor is a first vertical slice, not the advanced translator we agreed to build. The design draft is already present in `../Documentation~/DOCUMENT_FORMAT.md` and `../UIW.schema.json`; implementation must now proceed through these gates in order:

**Scope clarification:** Phase 4 is the core flexibility work, not a later optional enhancement. It must remove hardcoded Canvas/anchor assumptions and connect the schema 4 object/component model through validation, review, and execution. Convenience presets may help authoring but cannot constrain what a document can express. “Any changeable property” is bounded by Unity's serialized data APIs and explicit adapters; it does not mean arbitrary C# methods or code execution.

**Phase 4A implementation checkpoint (2026-11-09):** Added a schema 4 JSON value tree that preserves native JSON numbers, strings, arrays, objects, and null values; schema 4 documents parse, serialize, and receive initial structural checks for object IDs, hierarchy, sibling order, RectTransform shape, and component property paths. The review/build path reports schema 4 as unsupported rather than reading it as a legacy document. This checkpoint did not complete migration, full schema/semantic validation, Editor asset/type checks, or plan integration; it also did not include Unity verification. These remain open unless a later checkpoint records otherwise.

#### Phase 4A — Implement schema 4 and migration

- The schema 4 value tree, parser, serializer, and initial structural checks exist. Complete schema/semantic validation and deterministic migration from schema 1–3; migration stays in memory unless the user explicitly saves a converted file. Preserve represented behavior or block the affected plan with a diagnostic.
- Support document-wide object/component IDs, parent references independent of array order, stable asset/object/component references, and structured serialized property values.
- Implement multiple root Canvases and nested Canvas objects with render mode, CanvasScaler, sorting, camera/display references, and raycaster settings. Represent full RectTransform anchors, pivot, position, size/offset mode, rotation, scale, active state, and sibling order.
- Keep arbitrary compatible compiled Components open-ended. Support documented serialized property types; diagnose opaque custom serialization, unsupported values, unavailable package types, and prefab-only workflows rather than claiming they work.

**Gate:** schema 4 examples parse/serialize/validate; v1–v3 fixtures migrate without source mutation and preserve supported meaning. Review the actual JSON contract and diagnostics before Build integration.

#### Phase 4B — Connect the review plan to schema 4

- Generate one deterministic operation graph from the validated/migrated document and target scene; the review window and executor consume that same graph.
- Show Canvas/RectTransform/component/property/reference changes with before/after values and understandable dependencies. Users can select groups or individual operations. Unselected updates preserve the scene; unchecked content never means delete.
- Revalidate document, target scene, relevant scene state, assets/types, and dependency closure before Build. On stale input, refresh the plan, preserve selection only for unchanged operation IDs, and leave new operations unselected.

**Gate:** representative multi-Canvas responsive documents produce a stable, fully reviewable plan; invalid subsets cannot enable Build.

#### Phase 4C — Execute hierarchy, Canvas, and layout operations

- Create/find all selected objects before parenting so document order does not matter. Apply full RectTransforms, nested/multiple Canvas settings, supported layouts, masks/clipping, and generic component additions while preserving unowned/unselected scene content.
- Respect author-requested static/dynamic Canvas organization. Never auto split/merge Canvases or promise performance improvements without measurement.
- Keep all additions/updates/references explicit and Undoable; deletion remains opt-in and individually reviewed after ownership can be proven.

**Gate:** manually inspect generated hierarchy and Game view at target aspect ratios, including nested clipping/layout and multiple Canvases; rebuild and Undo without duplicates or collateral changes.

#### Phase 4D — Generic serialized properties and references

- Make every Unity-serialized field/property that Unity exposes through `SerializedObject` configurable when its value can be represented and assigned safely. This includes primitives, enums, nested structs, arrays/lists, and asset/document/scene object references; add adapters for additional serialized shapes instead of imposing a UI-component allowlist. Apply components before cross-object references.
- Any compatible compiled runtime Component is eligible when its serialized fields are supported; do not restrict authors to a UI control catalog. “Any changeable property” means the complete supported Unity serialization surface, not arbitrary runtime C# setters/methods or nonserialized state. Add explicit adapters for `[SerializeReference]`, package custom serializers, and persistent UnityEvent wiring before claiming those workflows. Unsupported serialized shapes must be identified by exact component/property path and reported before scene mutation.
- Add project-aware type/field/enum discovery and examples so AI can use real serialized paths and valid values rather than guessing. The catalog can be developed with this translator; the portable AI skill itself remains Phase 6.
- Keep event bindings explicit and separately selectable, preserving unrelated listeners and never invoking methods during Build.

**Gate:** verify representative built-in UGUI and custom component fields, including the listed UGUI Text settings, plus missing paths, type/value mismatches, and unresolved references. Unsupported shapes must fail before scene mutation.

#### Phase 4E — Finish execution recovery and acceptance

- Report completed planned work, current operation, additions/updates/property changes/dependencies/unselected changes, and the exact failing item. Progress is completed work, never elapsed-time estimates.
- Honor Cancel at safe operation boundaries and revert the build Undo group on cancellation/failure. Do not auto-save. Keep large-document work bounded and prevent concurrent Build actions.
- User manually tests success, partial selection, repeated build, Undo, Cancel at multiple points, and a failing operation in Unity before Phase 4 closes.

The Phase 4 gates above subsume the earlier checklist: the reviewed operation graph, explicit ownership/selection, input boundary, Undo/progress/cancellation behavior, and no-auto-save policy remain requirements.

**Exit review:** User manually builds in Unity, inspects hierarchy, undoes/rebuilds, and tries representative interactions before the next phase.

**Implementation checkpoint (2026-11-09):** Connected the reviewed selection to an undo-grouped, incremental Build action and separate progress window. The initial executor supports the implemented schema 1–3 Canvas preset, selected Text/Button/Image/Node objects, selected compiled component configurations, and two-pass component attachment/reference assignment. It creates selected objects before parenting, revalidates the document/scene plan immediately before mutation, honors Cancel at operation boundaries, and rolls back the current build on cancellation or failure. The builder no longer chooses or adds an input backend; it reports a missing EventSystem as information. This is a first Phase 4 slice, not the full Phase 4 deliverable: full RectTransform/render-mode/multi-Canvas/layout/masking authoring, generated event bindings, explicit deletion, and all custom/prefab workflows remain pending. Unity Editor compile, Build, Undo, Cancel, and visual checks are still required.

### Phase 5 — Unity behavior, input, and third-party integration

**Deliverable:** Well-documented support for common native controls, Unity input compatibility, and an extension path for specialized assets.

**Input boundary:** UIWeaver does not implement input backends and does not promise to understand every package-specific input workflow. It supports them through the project's compiled Unity components and their serialized configuration. Its responsibility is to inspect/report the setup it can observe, identify unresolved types and known package/assembly requirements, and leave backend selection and package installation to the user.

- Verify common UGUI control configurations: Button, Toggle/ToggleGroup, Slider, Dropdown, TMP input/text, ScrollRect, CanvasGroup, layout groups, LayoutElement, ContentSizeFitter, masks, selectable navigation, Animator, and AudioSource as requested by document examples.
- Treat common controls as examples/presets over Unity components, not a closed list of permitted UI types.
- Support explicit Button/UnityEvent bindings to valid public compatible methods on selected components. Validate target instance, delegate signature, and listener uniqueness. Do not execute methods during Build or expose arbitrary C# expressions.
- Make the event-binding policy visible: generated listener operations are explicit and separately selectable; existing user listeners are preserved. Do not allow listener replacement to be hidden in a generic field write.
- Generic components work when their serialized configuration is sufficient. For controls requiring child hierarchies, prefabs, factories, or setup APIs, support explicit prefab/template references or documented adapters; report what is not inferable.
- Ensure UIWeaver never compiles user C# from JSON. Attaching a compiled `[ExecuteAlways]`/editor-callback component may run its Unity callbacks; show every component addition in the review and make the user-initiated Build the consent boundary.
- XR/tracked devices and framework-specific integrations remain optional profiles/adapters, not an implied claim that all third-party assets work without setup.
- Inspect active EventSystems, available input modules, the project's selected input handling, applicable raycasters, and obvious conflicts/duplicates without imposing an input backend.
- Configure whichever input-related compiled Unity/project components are present through their supported serialized fields and object/asset references; do not make Input System UI actions a core-schema requirement.
- When a document references an unavailable input component/type, report the unresolved type and any package/assembly identity that can be established from the project/catalog. If the dependency is not discoverable, explain that the error is known but its package source cannot be identified automatically.
- Cover pointer/touch, keyboard navigation/focus/Submit/Cancel, and gamepad navigation in acceptance examples. World-space UI uses the relevant Unity raycaster. XR requires an explicit supported XR package/profile.
- Offer optional, individually selectable scene-level setup changes in the build plan. Package installation and project-wide input setting changes remain outside automatic Build; explain what the user must configure themselves.
- Keep input setup and button action wiring distinct: input modules route devices to UI; event bindings connect a control event to project behavior.

**Exit review:** User checks the chosen controls/packages in Editor and reports package-specific behavior; do not claim universal third-party compatibility.

### Forward translator stability gate

Before publishing the installable skill or moving into reverse export, confirm that:

- Valid and invalid documents produce clear outcomes; invalid plans do not change the scene.
- Parent order does not affect generated hierarchy, repeated builds do not duplicate objects/listeners, and unselected operations leave scene state untouched.
- Selected additions, updates, explicit deletions, references, and dependency failures are visible in the review and progress windows.
- Cancel/failure recovery is understood; completed work is undoable, and cancellation does not silently leave a partial generated UI.
- Representative responsive layouts, Canvas arrangements, custom components, and input setups pass the phase reviews.

This gate also requires an explicit support statement for serialized property types/adapters and package-specific workflows. A green analysis result must mean every selected requested value is either applied as described or rejected with a useful diagnostic before scene changes; no silent omissions.
- The user has completed required Unity Editor visual/interactive checks and agrees the translator is stable enough for the next product direction.

### Phase 6 — AI authoring skill and project context

**Deliverable:** Portable installable skill and project catalog workflow for AI-authored documents.

**Stability gate:** The draft can be explored and revised during Phases 1–5, but do not publish the installable skill until the forward translator's schema, review, build, undo/rebuild, and supported component workflows have passed the stability gate. The released skill must target a stable contract, not a moving implementation.

- Package skill instructions, formal schema, responsive layout cookbook, component/event/reference examples, validation guidance, and troubleshooting.
- The skill asks for or reads the project's component catalog/source context; it distinguishes discovered fields from inferred behavior and does not invent unavailable classes/assets/methods.
- Provide a read-only catalog export containing component identities, serialized fields/types, enum choices, required components, available assets, and input setup context where safe.
- The skill creates/edits the JSON and summarizes intended UI and behavior. It never invokes Build, alters Unity settings, writes code, or bypasses review.
- The first released skill focuses on creating a complete new document from a user's brief and project catalog. Editing existing scene UI or producing scoped reverse-sync patches remains deferred until a separate workflow is approved after the translator stability gate.
- For large documents, have the skill use bounded examples and validation feedback; require it to report context limits instead of pretending to have inspected omitted sections.
- When project access/catalog is unavailable, skill should state assumptions and ask for missing user/project context rather than fabricate dependencies.

**Exit review:** Install into a clean assistant environment, author a document in a sample project, inspect/validate it, and leave Build to the user.

### Phase 7 — Compatibility, performance, and release readiness

**Deliverable:** Verified compatibility claims and bounded performance guidance.

- Cover small and large hierarchies, multi-Canvas layouts, repeated updates, missing references, invalid field values, stale deletes, listener preservation, and Undo/recovery.
- Check runtime/editor assembly boundaries and supported Unity/package combinations.
- Profile Canvas rebuilds, layout cost, batches, vertices, raycasts, overdraw, and allocations using Unity Profiler/UI Profiler and Frame Debugger on representative targets. Do not assume more/fewer Canvases is always faster.
- Keep automated/non-interactive checks in automation where appropriate. For steps requiring Unity Editor interaction or visual judgment, stop and ask the user to run them; do not use command-line simulations as a substitute.
- Update examples, support matrix, troubleshooting, standalone `../CHANGELOG.md`, and release notes based on verified results.

**Exit review:** User performs any final manual Unity checks and approves the next release step.

## Freedom, validation, and action policy

**Allow:** Any compatible compiled runtime Component, custom scripts, third-party controls, multiple canvases, custom hierarchy/layout, Unity's serialized settings, varied valid colors/sizes, and project-selected input backends. Convenience presets may shorten common JSON but cannot prohibit valid component compositions.

**Reject before mutation:** malformed/unsupported schema; duplicate IDs or cyclic/missing parents; unresolved assets/references/types; editor-only or non-Component types in component slots; field/type mismatches; invalid event signature/target; missing dependencies that make the selected operations invalid; and non-finite values that Unity cannot meaningfully represent.

**Warn, explain, and preserve user choice:** layout-controller conflicts, suspicious scaling, canvas splits likely to add batching cost, missing safe-area handling for a stated mobile target, raycast/mask cost, custom scripts whose semantic setup is unknown, or package-specific setup that cannot be inspected. Do not reject merely because a valid configuration is unusual.

**Selection rules:** Every proposed add/change/remove is listed. Selected means apply; unselected means omit this operation and preserve existing state. Removal is a separate, opt-in operation. Dependencies are visible and linked. Invalid selected combinations cannot be built until the user adjusts the selection, but the tool does not silently override that selection.

## Deliberately out of the initial core

To avoid overengineering, initial work does not add a UIWeaver-owned input abstraction, custom animation engine, theme engine, procedural graphics system, AI service/plugin, runtime JSON loader, or automatic responsive breakpoint system. Existing Unity components/assets and the generic component path cover user needs where possible. Add a dedicated feature only after a concrete use case and phase review.

## Research references

- Unity, [Optimization tips for Unity UI](https://create.unity3d.com/Unity-UI-optimization-tips) — Canvas rebuild/batching and static/dynamic Canvas tradeoffs.
- Unity, [Canvas Scaler manual](https://docs.unity.cn/2022.3/Documentation/Manual/script-CanvasScaler.html) and [Designing UI for Multiple Resolutions](https://docs.unity.cn/2023.2/Documentation/Manual/HOWTO-UIMultiResolution.html) — scaler modes, reference resolution, aspect ratios, and responsive layout.
- Unity, [RectTransform manual](https://docs.unity3d.com/cn/2018.3/Manual/class-RectTransform.html) — parent-relative anchors, pivot, position, dimensions, and offsets. Confirm details against the supported Editor version.
- Unity, [RequireComponent API](https://docs.unity3d.com/6000.0/ScriptReference/RequireComponent.html) — declared same-object dependencies and limits.
- Unity, [UnityEventTools API](https://docs.unity3d.com/6000.0/ScriptReference/Events.UnityEventTools.html) — Editor APIs for persistent UnityEvent listeners.
- Unity, [InputSystemUIInputModule API](https://docs.unity3d.com/Packages/com.unity.inputsystem%401.4/api/UnityEngine.InputSystem.UI.InputSystemUIInputModule.html) — EventSystem input routed from Input Actions. Confirm documentation version against the supported package.
- Unity, [UI and UI Details Profiler](https://docs.unity3d.com/ru/current/Manual/ProfilerUI.html) — layout/render time, Canvas batches, vertices, and batch-breaking causes.
- Unity, [GlobalObjectId API](https://docs.unity3d.com/6000.0/ScriptReference/GlobalObjectId.html) — Editor-only stable object IDs and scene/unsaved-object caveats.
- Unity, [EditorJsonUtility.ToJson](https://docs.unity3d.com/6000.0/ScriptReference/EditorJsonUtility.ToJson.html) — Editor object serialization and the limitation for scene-object references.
- Unity, [SerializeReference](https://docs.unity3d.com/6000.0/ScriptReference/SerializeReference.html) — managed-reference serialization limits and behavior.
- Unity, [Prefab instance overrides](https://docs.unity3d.com/es/current/Manual/EditingPrefabViaInstance.html) — user overrides and per-property/component change workflows that round-trip tooling must preserve.
