# UIWeaver Change Log

This file records UIWeaver package and example-document changes. UIW JSON files keep their own semantic `version` field, but do not contain change-log arrays.

## 3.1.1 — 2026-12-11 (Correct Mission Control serialized paths)

- Corrected the Toggle's graphic field to Unity's serialized `graphic` field and its value-change event path to `onValueChanged`.
- Removed unsupported generic serialized assignments from CanvasGroup. The component remains attached; the demo controller configures it through its public runtime API when opening the dialog.
- Incremented `Schema4MissionControl.json` content revision to `1.0.1` and documented the correction.
- Verified these field names against the host UGUI source. `git diff --check` only; re-analyze/build and interaction still require manual Unity Editor verification.

## 3.1.0 — 2026-12-11 (Schema 4 RectTransform references and responsive stress example)

- Added the typed `$transform` reference so schema 4 can configure Unity fields that require a document object's RectTransform, including ScrollRect viewports/content and Slider fill/handle slots. Validation verifies the object ID, review plans include the referenced object dependency, and Build resolves it to the generated RectTransform.
- Added `Schema4MissionControl.json`, a responsive 112-GameObject example with multiple/root and nested Canvases, reference-resolution scaling, layout groups, content fitting, masked scrolling, Buttons, Toggle, Slider, an optional Scene reference, a Sprite asset reference, grouped changes, and persistent UnityEvent bindings.
- Added the external `UIWDemoMissionController` example script for page navigation, modal confirmation, density/accent controls, and transient notifications. It does not load scenes or require an input package; the project must provide its own EventSystem/input module for interaction.
- Updated schema, format, README, and example guides. The new sample document starts at content version `1.0.0`.
- `git diff --check` and source review only. Unity compile, Build, Undo, Play Mode interaction, and wide/square/portrait layout checks remain manual Editor verification.

## 3.0.1 — 2026-12-11 (Correct schema 4 Text font-size path)

- Corrected the Schema4Draft example's legacy uGUI Text font-size serialized path to `m_FontData.m_FontSize`, and incremented that document's content version to `1.0.1`.
- Corrected the documented v1-to-v4 Text migration mapping to use Unity's nested FontData serialized paths.
- The old root-level `m_FontSize` path caused UIW2101 because it is not a serialized field on `UnityEngine.UI.Text`; current uGUI stores it inside its serialized `m_FontData` field.
- `git diff --check` only; manually re-analyze/build the example in Unity to confirm the project import and assignment.

## 3.0.0 — 2026-12-10 (Initial schema 4 translator)

- Connected schema 4 parsing and validation to the read-only review planner and incremental, cancellable, Undo-aware Scene Build path.
- Added reviewable GameObject/component/event operations, hierarchy and reference dependencies, Canvas/CanvasScaler/GraphicRaycaster configuration, full RectTransform application, multi-Canvas hierarchies, generic serialized property assignment, asset/document/scene references, and persistent UnityEvent listener additions.
- Added indexed operation and object lookups during analysis to avoid repeated linear scans as hierarchy and component counts grow.
- Added Scene-reference ObjectFields in the review window so documents can declare and receive project-specific Scene objects before Build.
- Kept schema 1–3 processing on its existing path and updated the public README, format guide, sample guide, schema description, and development status.
- Known limits: no automatic schema 1–3 migration; no full Unity serialization coverage or prefab/custom-serializer adapter; unsupported property values fail and roll back; event update/removal workflows are not implemented.
- Static source review only. Unity compilation, review-window layout, schema 4 Build/Undo/cancel, references, multi-Canvas behavior, and UnityEvent behavior still require manual Editor verification.

## 2.5.25 — 2026-12-10 (Light theme hierarchy icon contrast)

- Darkened the UI Hierarchy GameObject and Canvas icons in Unity's light Editor theme; retained their normal appearance in the dark theme.
- Source review and `git diff --check` only. Confirm icon contrast in the Unity light theme.

## 2.5.24 — 2026-12-10 (AI-friendly prototyping positioning)

- Expanded the public README to explain the optional AI-to-UIW-JSON workflow, rapid native uGUI prototyping, iteration, and exploring alternative concepts.
- Marked dedicated side-by-side comparison and temporary preview as unavailable so the product story stays aligned with current capabilities.
- Source review and diff checks only; external search position is not guaranteed.

## 2.5.23 — 2026-12-10 (Inspector color correction and README discoverability)

- Kept Add/Update semantic colors in UI Hierarchy rows and restored the Inspector Change field to the standard neutral property style.
- Updated the public README title and opening description to clearly identify UIWeaver as a Unity UI generator from JSON, with accurate workflow, feature, and compatibility wording.
- Source review and diff checks only; Unity visual review and external search ranking are not verified or guaranteed.

## 2.5.22 — 2026-12-10 (Inspector cues and successful build close)

- Added Unity's built-in Inspector icon to the Inspector heading and tinted the Change value field with the theme-aware Add/Update status background as well as its semantic text color.
- Successful builds now show their completed result briefly and close the progress window after 1.2 seconds. Failed and canceled builds remain open for review or copying.
- Source review and diff checks only; Unity icon rendering and the build-window timing need manual Editor verification.

## 2.5.21 — 2026-12-10 (Inspector status cues)

- Colored Add statuses with the theme-aware success tone and Update statuses with the theme-aware warning tone in both the UI hierarchy and Inspector change value.
- Right-aligned the Inspector's `Read only` label opposite its heading and removed `preview` from the text.
- Source review and diff checks only; Unity rendering still needs manual verification.

## 2.5.20 — 2026-12-10 (hierarchy selection count and minimum size)

- Moved the selected/total count to the right side of the UI Hierarchy heading and shortened it to a fraction such as `81 / 81`.
- Set the Document Builder minimum window size to 480 × 520 so the review panes, controls, and fixed build footer retain usable space when resized.
- Source review and diff checks only; docked and resized window behavior needs manual Unity review.

## 2.5.19 — 2026-12-10 (compact selection count)

- Removed the width-limited blue selection progress bar, which looked clipped and could be mistaken for build progress. The all/partial/none toggle remains the visual state; a concise count sits beneath the selection controls.
- Source review and diff checks only; Unity visual review remains manual.

## 2.5.18 — 2026-12-10 (review header hierarchy)

- Removed the repeated instructional line from the analyzed state, reduced the completed-analysis note to the target Scene, renamed the outer review section to avoid repeating the inner UI Hierarchy heading, and removed duplicate diagnostic and change totals from section headings/status badges.
- Kept the selected/total count in one compact, width-limited meter below the selection controls.
- Source review and diff checks only; confirm visual balance in the Unity Editor.

## 2.5.17 — 2026-12-09 (current dropdown API)

- Replaced the deprecated `GenericDropdownMenu.DropDown` overload with the `DropdownMenuSizeMode.Auto` overload documented for the host Unity 6000.3 line.
- Static diff validation only; Unity recompilation remains pending Editor verification.

## 2.5.16 — 2026-12-09 (selection review clarity)

- Removed duplicated object/change totals from the review foldout title and replaced the explanatory paragraph with a compact included-changes meter.
- Changed the group selector from a flat toolbar menu to a labeled button with a native Unity dropdown, preserving per-group checked state and toggle behavior.
- Source review and diff checks only; Unity compilation and rendered layout still need manual Editor verification.

## 2.5.15 — 2026-12-09 (review action placement and native control styling)

- Moved the group selector into the Unity hierarchy selection toolbar, replaced detached toolbar-style copy actions with standard labeled buttons, and placed copy actions after their diagnostic/build content at the lower right.
- Added a per-issue copy action in the diagnostic details and retained a separate whole-report copy action.
- Source/layout review completed; Unity compilation and visual review are pending manual Editor verification.

## 2.5.14 — 2026-12-09 (early development status notice)

- Clarified in the public README that UIWeaver is not a final or production-verified release and that bugs, incomplete features, and compatibility issues are expected.

## 2.5.13 — 2026-12-09 (neutral diagnostics and clearer package layout)

- Renamed clipboard actions and copied content to developer-focused terms such as Copy diagnostics and Copy build log; removed prompt boilerplate from the reports.
- Rewrote the public README and examples guide with product-first wording, moved technical references and internal development notes into clearly named Unity-excluded folders, and renamed two example documents to describe their contents.
- Renamed `Examples/Ningem.json` to `Examples/MainMenuFixedSpacing.json` and the timestamped typography sample to `Examples/TypographyStudio.json`; both `.meta` files moved with their documents.
- Preserved the Unity script and Sprite locations and their metadata. Static reference and diff checks passed; Unity import and visual review remain pending.

## 2.5.12 — 2026-12-09 (build result copy control compile fix)

- Imported `UnityEditor.UIElements` for the build result `ToolbarButton`; the missing namespace caused a compile error in the Editor progress window.
- Static diff validation passed. Unity recompilation remains for manual Editor verification.

## 2.5.11 — 2026-12-09 (copyable diagnostic reports)

- Added a Copy diagnostics action in the review window. It copies errors, warnings, and notes with document path, schema, diagnostic code, and location.
- Added copy actions for build/preparation outcomes in the main review window and the build progress result. Copied build reports include document and active Scene context where available.
- No automatic log files or Console output were added; copying stays explicit and user-controlled.
- Source changes reviewed and `git diff --check` run. Unity compilation and clipboard/window interaction remain pending manual Editor verification.

## 2.5.10 — 2026-12-09 (schema 4 validation and translator reliability)

- Expanded schema 4 validation for requirements, scene references, Canvas/scaler/raycaster settings, sorting, event bindings, and typed object/component/asset references. Invalid values now report the field and reason before the document can be used.
- Made hierarchy validation linear by memoizing parent paths, and bounded Unity-bound numeric values to representable float/int ranges in both the runtime validator and schema.
- Made component type discovery continue when an individual assembly cannot be scanned, preserving usable types from other assemblies and including a diagnostic hint when a requested type is missing.
- Schema 4 remains unavailable to the scene builder; this change only strengthens its parser/validation path. Static source/schema checks were performed; Unity compilation and Editor scenarios remain pending manual review.

## 2.5.9 — 2026-12-09 (defensive review and build cleanup)

- Isolated document-picker asset scan failures so one unreadable/importing asset cannot block other UIW documents; report skipped items in the picker.
- Hardened hierarchy and diagnostic rendering against missing IDs, null planner rows, stale list indices, and disappearing Sprite references. Invalid-ID objects are omitted from the preview while diagnostics remain available.
- Protected pre-build re-analysis/step creation and build-window startup/rollback cleanup from exceptions. The progress window now resets its running state even when Unity reports an Undo rollback failure.
- Reduced Inspector header padding and property-row minimum height slightly. No schema or planned scene behavior changed. Static diff validation passed; Unity compilation and Editor interaction/layout review remain pending.

## 2.5.8 — 2026-12-09 (Inspector asset and color previews)

- Changed the Image component's Source Image from a raw path to a clickable Unity asset reference with a thumbnail, readable asset name, and path tooltip. Clicking selects and pings the Sprite in the Project window.
- Added color swatches alongside exact RGBA values in Text, Button Image, and Image previews. Swatches clamp HDR values only for display; their numeric values remain unchanged.
- Replaced generic component/file icons where possible with Unity type thumbnails and a script icon fallback. Required-component rows now resolve and display the actual required component type.
- No document format or scene-build behavior changed. Unity compilation and rendered icon/asset-ping checks remain pending manual Editor review.

## 2.5.7 — 2026-12-07 (review pane sizing and dependency foldouts)

- Fixed the split layout so the hierarchy has a draggable minimum-bounded dimension with no maximum, while the Inspector grows into the remaining space. The split now fills to the fixed Build footer, with selection status above it.
- Made Required components, Required changes, and Used by sections collapsed-by-default foldouts with Unity component icons.
- Reduced the workflow header's share of short windows so the review panes retain more vertical room without changing the window's default/minimum size.
- No schema or scene-build behavior changed. Unity compilation, docking, divider bounds, and foldout visuals remain pending manual Editor checks.

## 2.5.6 — 2026-12-07 (responsive review and Inspector preview)

- Removed the forced minimum window size. The review switches to stacked panes below the narrow-width threshold and side-by-side panes when there is enough width; each layout keeps its own saved divider position.
- Reworked Inspector preview rows to show document/build values in Unity-style property fields. Removed generic Button click explanations and setup filler; Button reports when the document declares no UnityEvent bindings.
- Unity compilation, docking behavior, automatic layout switching, and visual review remain pending manual Editor checks.

## 2.5.5 — 2026-12-07 (resizable review panes)

- Placed the hierarchy and Inspector preview in a side-by-side draggable UI Toolkit split view with a persisted divider position and a minimum editor window size (superseded by the responsive layout in 2.5.6).
- Made the hierarchy fill its pane instead of sizing itself to currently visible rows; long Inspector details now scroll independently. The Build action remains in the fixed footer.
- No schema or scene-build behavior changed. Unity compilation and visual sizing checks remain pending manual review.

## 2.5.4 — 2026-12-07 (hierarchy-first change review)

- Unified the review surface into a virtualized Unity-style hierarchy with subtree inclusion toggles, aggregate partial states on parents, search, and the existing build-group selector.
- Added read-only Inspector previews for the selected UI object, including Rect Transform values, built-in UGUI components, configured custom-component names/toggles, and dependency links. Built-in components remain non-selectable in this preview; custom Inspector UI and fields are not invoked.
- Kept schema parsing, operation planning, dependency resolution, and Build execution unchanged. Static source review was performed; Unity compilation and visual/interaction checks remain pending manual review.

## 2.5.3 — 2026-12-06 (hierarchy icon compile fix)

- Removed an unnecessary `ScaleMode` assignment from the hierarchy icon. Unity reported the explicitly qualified enum namespace was unavailable; the fixed-size square icon uses the Image control's default scaling.
- Recorded the root cause and prevention rule in `Development~/ERROR_LOG.md`. Unity recompilation still needs confirmation in the Editor.

## 2.5.2 — 2026-12-06 (Unity-style hierarchy preview)

- Replaced the flat, text-indented hierarchy preview with a virtualized UI Toolkit `TreeView`, so nested objects have Unity-style indentation and working expand/collapse arrows.
- Added Unity's built-in GameObject icon to each row and simplified labels to the generated GameObject names, including the builder's `UIW_Canvas` root name.
- Recorded the hierarchy-preview visual rule in `Development~/AGENTS.md`. Unity Editor compilation and visual review still need to be performed by a person.

## 2.5.1 — 2026-12-05 (document picker and change details polish)

- Added a clear dropdown caret to the UIWeaver document selector and constrained the selected filename to a single ellipsized line, keeping the control compact and recognizable.
- Restyled selected change details as a subtle, fully outlined card aligned to the review content, with balanced internal spacing instead of a left-indented stripe.
- The Unity Editor rendering still needs the user’s manual review at normal and narrow window sizes.

## 2.5.0 — 2026-12-04 (filtered UIW document picker)

- Replaced the generic `TextAsset` picker with a searchable Unity popup that lists only imported `.json` assets carrying the `format: "uiw"` marker.
- Included the asset path under each filename so same-named documents can be distinguished. Kept malformed UIW JSON candidates selectable so analysis can still report their errors.
- Unity Editor compilation and picker interaction still need manual review.

## 2.4.2 — 2026-12-04 (change review hierarchy and compact Inspector)

- Renamed the first action to **Proceed to Review**, with **Re-analyze** after a report exists, and disabled it until a document is selected.
- Removed the group-instructions sentence; the review list now relies on its visible group rows and selection controls.
- Disabled horizontal scrolling in review/property lists, constrained rows to the viewport, and tightened Inspector spacing. The selected change now reads as an action/summary followed by GameObject, Rect Transform, UI component settings, custom component properties, and related changes.
- Unity Editor rendering still needs manual review at normal and narrow window sizes.

## 2.4.1 — 2026-12-04 (review window overflow fix)

- Put the review content in a bounded vertical scroll area so expanded sections and long change details stay reachable within the Editor window.
- Kept the Build action and its guidance in a fixed footer, and allowed detail rows and related-change links to shrink to the available width.
- Unity Editor rendering still needs manual review at normal and narrow window sizes.

## 2.4.0 — 2026-12-04 (inspector-style change details)

- Rebuilt selected-change details as separate Inspector sections and labeled rows for action, target GameObject, UI type, planned layout, appearance, text/button/image settings, and custom component properties.
- Read custom component property names and configured values from the selected element's JSON, with readable labels and a virtualized property list.
- Presented required changes and dependent operations as separate linked entries with their reasons; kept raw IDs and source summaries collapsed under Technical details.
- Unity compilation and the rendered Inspector layout still need manual Editor review.

## 2.3.0 — 2026-12-04 (first-run review workflow clarity)

- Reframed the Editor window around choosing a UI document, analyzing the active scene, reviewing changes, and building only selected changes.
- Reordered the main sections so scene changes are primary, the UI hierarchy is secondary, and technical diagnostic codes/IDs are revealed on demand.
- Rewrote selection, issue, dependency, Undo, and unsaved-scene messages in customer-facing Unity language. Added durable first-run UX rules and recorded the lesson in `Development~/ERROR_LOG.md`.
- Unity Editor compilation and rendered appearance have not yet been manually verified.

## 2.2.0 — 2026-11-09 (schema 4 parsing foundation)

- Added a schema 4 JSON value tree that preserves native JSON values for generic serialized component properties, with parse/serialize support and initial structural checks for IDs, hierarchy, sibling ordering, RectTransform sizing, and component property paths.
- Made the legacy review/build path stop with a clear diagnostic for schema 4, instead of attempting to read the new object model as schema 1–3.
- Clarified Phase 4's target as the full safely representable Unity-serialized field surface across any compatible compiled component, rather than a fixed UI-component/property allowlist. Arbitrary runtime setters and nonserialized state require explicit adapters and are not implied.
- Schema 4 migration, complete schema/semantic validation, reference resolution, and scene execution remain in progress.

## 2.1.0 — 2026-11-09 (Phase 4 scope and order clarified)

- Clarified that the current schema 1–3 reviewed-plan builder is only a Phase 4 vertical slice. Multiple/nested Canvases, full RectTransforms/layout, schema 4 parsing/migration, and generic serialized UI property support remain Phase 4 requirements.
- Split Phase 4 into ordered schema/migration, review-plan, hierarchy/Canvas/layout, generic property/reference, and execution/recovery gates so advanced translator work is not deferred to the authoring skill phase.
- Updated stale roadmap checkpoints to reflect the implemented input-package decoupling and current build slice.

## 2.0.1 — 2026-11-09 (progress window scene namespace fix)

- Imported `UnityEngine.SceneManagement` in the build progress window so its `Scene` field and method parameter resolve. Recorded the compile error and namespace lesson in `Development~/ERROR_LOG.md`.

## 2.0.0 — 2026-11-09 (reviewed-plan build execution)

- Connected **Build Selected** to the exact reviewed operation selection. The builder reanalyzes the source and active scene immediately before mutation and asks for another review if the plan changed.
- Added an incremental temporary progress window with completed-work percentage, current operation, cancellation, success/failure feedback, and one named Undo group. Cancel and operation failure revert the current build; successful builds remain unsaved and undoable.
- Apply selected UI objects before parenting, then attach configured compiled components before setting serialized fields/references. Parent order in the document no longer controls object lookup during build.
- Removed automatic Input System backend selection and its compile-time package dependency from the builder. A missing EventSystem is reported as information; UIWeaver leaves input setup to the project owner.
- This is the initial Phase 4 slice for current schema versions 1–3. Full RectTransform/render modes, multiple canvases, layout/masking features, events, deletion, and specialized prefab workflows remain unimplemented.

## 1.9.4 — 2026-11-09 (review detail layout correction)

- Removed the redundant **Deselect All** button; the mixed-state **Select all changes** toggle handles selecting all, clearing all, and communicating partial selection.
- Rebuilt the selected-change details as a vertical, content-sized inspector region with wrapped title, summary, target, and dependencies. Removed the HelpBox USS class that had arranged custom detail content horizontally and expanded it into a mostly empty block.
- Added durable visual review rules and logged the screenshot-confirmed layout failure and its root cause in `Development~/AGENTS.md` and `Development~/ERROR_LOG.md`.

## 1.9.3 — 2026-11-09 (selection and inspector review UX)

- Moved bulk selection out of the search toolbar into a dedicated **Select all changes** mixed-state toggle and **Deselect All** action. Partial selections show the mixed state; Deselect All enables only when there are selected changes.
- Made selecting/deselecting operations cascade through their prerequisites and dependent operations, retaining shared dependencies only while another selected operation still needs them. This keeps the review selection coherent without requiring users to chase dependency links.
- Styled the selected-change explanation as a distinct, compact inspector-style details area below a shorter virtualized changes list.
- Made the entire group header surface expand or collapse its group (while preserving the independent selection toggle).

## 1.9.2 — 2026-11-09 (group hierarchy and dependency ownership)

- Replaced plus/minus group controls with Unity's native Foldout caret and visually separated group headers from indented child changes.
- Ordered each element's primary operation before its automatically required-component entries, making the source change easier to spot in the group.
- Added clickable **Required by** links on dependency details. Following a link expands the owning group, clears filtering if needed, and focuses the operation that caused the dependency to appear.

## 1.9.1 — 2026-11-09 (clearer plan selection and dependencies)

- Added a **Select All** action to the proposed-changes review. Analysis continues to preselect the valid plan; the action lets users deliberately restore that selection after deselecting items.
- Opened the Proposed Changes section after analysis so the review controls are discoverable at the step where users need them; the list stays virtualized and groups stay collapsed.
- Made named build groups collapsed by default, with an expander to reveal their individual changes. Group checkboxes still select or clear every change in that group; ungrouped changes remain individually selectable.
- Added plain-language reasons to dependency details and selection-conflict feedback. Required Unity components identify the component types that require them, and relationships explain what must exist first and why.
- Kept Build disabled in Phase 3; the window states that Phase 4 will apply only the reviewed selection with Undo.

## 1.9.0 — 2026-11-09 (named build-review groups)

- Added optional `buildGroup` metadata to UIW elements. It groups related object, configured-component, and required-component changes in Editor review only; it does not create or alter generated UI objects. The field is backward-compatible and does not change `schemaVersion`.
- Replaced global/type-based selection controls with author-named group selection and individual ungrouped component/change selection.
- Added plain-language operation labels and summaries. Stable IDs and raw operation details are hidden under Technical details.
- Consolidated the main menu entry at Tools → UI Weaver → Document Builder and added explicit Choose/Analyze and Review states in that window. Removed the legacy whole-document Build menu entry so users cannot bypass review; the old executor is retained but not exposed until Phase 4 replaces it.
- Updated `Examples/ComplexDashboard.json` with Primary Navigation, Mission Launch, Fleet Readiness, Active Objectives, Footer Actions, and Component Showcase groups; advanced its document content version to `1.4.2`.

## 1.8.0 — 2026-11-09 (Phase 3 review selection)

- Added a collapsed, virtualized document hierarchy; selectable proposed operations; Select All/Select None and select/deselect-by-operation-type controls; selected-operation counts; and dependency-conflict feedback. The read-only context now names the active target scene.
- Kept this checkpoint read-only. The Build action is visibly deferred until Phase 4, when the reviewed plan will be applied with Undo and progress/cancellation handling.
- Updated the roadmap to place the build progress window with scene mutation in Phase 4, preserving the Phase 3 exit review before any scene changes are connected.

## 1.7.7 — 2026-11-09 (compact analyzer styling)

- Restored native Unity sizing for the document picker and Analyze action by removing forced heights, widths, and bold styling; shortened the action label to fit the row naturally.
- Reduced status panel padding and accent border thickness, and muted the semantic status colors while preserving contrast and active-theme awareness.

## 1.7.6 — 2026-11-09 (UI Toolkit GUI context fix)

- Removed `GUI.skin` access from the analyzer's UI Toolkit `CreateGUI` method. The Analyze button now relies on Unity's native themed button styling, with its enlarged size and bold label preserving prominence.

## 1.7.5 — 2026-11-08 (clearer analyzer state)

- Replaced the generic status HelpBox with a prominent state banner: green when no errors are present, red when errors exist, and neutral before analysis. Warning counts remain amber in separate color-coded error/warning/note/change badges.
- Increased analyzer text sizing and spacing, made **Analyze Document** a larger primary action, and moved the read-only notice to a quiet standalone label instead of a comment-style box.

## 1.7.4 — 2026-11-08 (compact theme-aware analyzer)

- Changed the analyzer report to show a compact status/count summary, collapsed details on demand, virtualized diagnostic and operation lists, and full details only for the selected row. Retained per-error and copy-all actions.
- Replaced custom-colored report cards with native UI Toolkit toolbar, foldout, list, and HelpBox controls that follow the active Unity Editor theme.
- Added a durable rule requiring modern, theme-aware Unity Editor UI and on-demand/virtualized detail for large documents.

## 1.7.3 — 2026-11-08 (preflight compile fix)

- Restored the `System.Text` import used by the read-only preflight's bounded unmatched-object summary after Unity reported CS0246 for `StringBuilder`.
- The changelog SourceAssetDB timestamp warning reflects Unity indexing an older timestamp while the file was being edited; no malformed Markdown/YAML content was indicated.

## 1.7.2 — 2026-11-08 (Unity metadata fix)

- Corrected the three new preflight Editor script metadata files after Unity reported YAML/GUID parse failures. Replaced hand-authored importer blocks with the package's minimal `fileFormatVersion` and GUID format; preserved GUIDs. Unity reimport confirmation is pending.

## 1.7.1 — 2026-11-08 (preflight report window)

- Changed **Tools → UI Weaver → Analyze Selected Document** to open a dedicated UI Toolkit EditorWindow with a document picker, Analyze action, diagnostics cards, and a readable proposed-change list.
- Added per-error **Copy Error** controls and **Copy All Errors**. Copied diagnostics include document, schema, code, location, and message context.
- Removed report and exception logging from the analysis command; the analysis result stays in the window. The preflight remains read-only.

## 1.7.0 — 2026-11-08 (Phase 2 preflight checkpoint)

- Added a read-only **Tools → UI Weaver → Analyze Selected Document** command that reports validation diagnostics and an ordered plan for currently supported schema 1–3 documents without changing the active scene.
- Added scene-ID duplicate detection, Sprite preflight, component binder validation, `RequireComponent` dependency discovery, and explicit reporting of the prototype's current automatic Input System/EventSystem setup.
- Added bounded report summaries, stable operation identifiers/dependencies, and cached serialized-field type resolution. Scene component discovery traverses only the target scene hierarchy.
- Documented why unmatched scene objects are not proposed for deletion: existing ID markers do not identify their source document. Schema 4 remains unimplemented.
- Moved the existing Build window command under the agreed Unity menu path, **Tools → UI Weaver**.

## 1.6.0 — 2026-11-08 (schema review)

- Clarified that schema 4 uses an open GameObject + compiled Component model for built-in, user, and third-party controls, while package-specific prefab/custom-serializer workflows require explicit capability support and must not be claimed implicitly.
- Made migration behavior explicitly representation-only and behavior-preserving, with diagnostics/blocking for data that cannot be converted safely.
- Added explicit UnityEvent dynamic/static argument modes to the schema contract and JSON Schema.
- Marked Phase 1 design review complete; schema 4 remains unimplemented and the current parser still supports versions 1–3.

## 1.5.0 — 2026-11-08 (schema design draft)

- Added a proposed schema 4 format specification, JSON Schema, and responsive menu example covering multiple Canvas-capable object hierarchies, full RectTransforms, generic component IDs/values, asset/object/scene references, package diagnostics, events, and migration rules.
- Added an internal authoring skill draft to evaluate schema clarity. Schema 4 is not implemented; the current parser/build window still supports schema versions 1–3.

## 1.4.1 — 2026-11-06

- Re-encoded the dashboard's shared white Sprite after Unity's importer rejected the original PNG with an IDAT CRC error; advanced the dashboard content revision to `1.4.1`.

## 1.4.0 — 2026-11-06

- Added schema version 3 generic `Node` elements with a `components` list. Any concrete runtime Unity `Component` can now be attached/configured, including third-party UI controls, without adding a UIWeaver type adapter.
- Retained legacy `scripts` configuration and Text/Button/Image convenience presets for existing documents.
- Expanded serialized field configuration with 64-bit numeric, integer vector, Rect, Bounds, Quaternion, LayerMask, and indexed array/list support.
- Added same-element component references and stable-ID references between generated elements; component references are prevalidated and assigned after all components exist.
- Included array size before indexed field values, and recognized built-in UnityEngine assemblies as runtime-safe while continuing to reject Editor-only components.
- Migrated the complex dashboard's custom behavior entries from `scripts` to `components` and added a generic Node built from Image, Button, and user script components; its document is schema version 3 and content version `1.4.0`.

## 1.3.0 — 2026-11-06

- Removed the validation rule requiring nonblank text on every Button; image-only and unlabeled controls are valid.
- Added a Sprite-backed `Image` element type with preflight asset validation before scene mutation.
- Introduced `schemaVersion: 2` for Sprite-backed Images while continuing to accept existing version 1 documents.
- Relaxed validation so font size is required only when an element displays text, zero-sized RectTransforms are permitted, and finite HDR color values outside 0–1 are accepted.
- Replaced the dashboard's button-shaped backgrounds with Images and separated fleet card headings from values to prevent overlap.
- Reset generated Canvas and element local rotation/scale during Build, so stale transform scaling cannot distort regenerated UI. Kept the existing 1920×1080 Scale With Screen Size CanvasScaler configuration.
- Updated the dashboard to use a full-reference-resolution backdrop and non-overlapping fleet card labels/values; incremented its content version to `1.3.0`.

## 1.2.1 — 2026-11-06

- Temporarily added optional `hideLabel` support after the dashboard's whitespace-only backdrop label failed validation. This was superseded in 1.3.0 by optional Button text and a dedicated Image element.

## 1.2.0 — 2026-11-06

- Added `Examples/ComplexDashboard.json`, a 30-element nested command dashboard that exercises the supported text, button, color, stable ID, hierarchy, and custom script configuration features.
- Added a standalone runtime example button behavior configured by JSON. Its launch and settings buttons provide visible click feedback without requiring or loading a scene.
- Initialized the demo behavior's serialized click option explicitly to keep the Unity compiler warning-free.
- Removed the scene-loading script configuration from the basic Main Menu example so building that example does not depend on scene configuration. Its content revision is now `1.1.1`.
- Added example build/run instructions and documented the current schema limits.

## 1.1.0 — 2026-11-06

- Added per-element script references and typed serialized field configuration. The Build tool resolves compiled `MonoBehaviour` types, validates their fields, and attaches/configures them in the Editor.
- Added `UIWSceneReference` with a drag-and-drop Editor Scene picker, and `UIWLoadSceneButton`. The Main Menu Play button's configured scene is resolved and checked against Build Settings before building.
- Added a scene-loading button example configured from JSON. The current project only has `SampleScene` enabled, so the example targets that scene; change the JSON scene path to your destination scene when it is added to Build Settings.

## 1.0.2 — 2026-11-06

- Moved document edit history out of JSON and into this file. Preserved the existing UIW document versions.
- Deferred the proposed Canvas-level ID registry redesign. The existing per-element `UIWElementIdentity` approach remains in place for now.

## 1.0.1 — 2026-11-06

- Fixed the Build window's UI Toolkit and UGUI namespace errors by importing `UnityEditor.UIElements` and aliasing UGUI types.

## 1.0.0 — 2026-11-06

- Added the initial JSON document schema, parsing, serialization, validation, stable IDs, UGUI Build window, and Main Menu example.

## Migrated UI document history

- `Examples/ComplexDashboard.json` — document version `1.4.2`: added optional Editor-only build-review groups for navigation, mission launch, fleet readiness, objectives, footer actions, and component showcase. Generated UI meaning is unchanged.
- `Examples/ComplexDashboard.json` — document version `1.4.1`: generic component-list showcase using schema version 3 and a valid shared Sprite asset.
- `Examples/MainMenu.json` — document version `1.1.1`: removed the scene-loading script configuration; basic menu no longer depends on Build Settings.
- `Examples/MainMenu.json` — document version `1.0.0`: initial title and Play button.
- `Examples/Ningem.json` — document version `1.1.1`: fixed vertical overlap by adjusting button heights and spacing.
