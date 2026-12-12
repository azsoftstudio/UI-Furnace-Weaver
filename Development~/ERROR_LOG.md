# UIWeaver Error Log

## 2026-12-11 — Mission Control sample used invalid Toggle and CanvasGroup serialized paths

- **Failure:** Unity 6000.3.16f1 reported UIW2101 for Toggle `m_Graphic` and CanvasGroup native properties, and UIW6003 for Toggle event `m_OnValueChanged`.
- **Root cause:** The sample inferred private-style serialized names from Inspector concepts. In this UGUI version Toggle exposes `graphic` and `onValueChanged` as public serialized fields. CanvasGroup exposes native-backed runtime properties without matching serialized properties discoverable by this builder path.
- **Correction:** Changed the Toggle references to `graphic` and `onValueChanged`; removed CanvasGroup property assignments while retaining the component and configuring it via the example controller's runtime API. Incremented the sample document revision to `1.0.1`.
- **Verification:** Confirmed names against the host UGUI source and ran `git diff --check`. Re-analyze, Build, and Play Mode behavior remain manual Editor checks.
- **Prevention:** Verify each schema property and UnityEvent path with the target type's actual SerializedObject field names; public API properties are not necessarily serialized property paths.

## 2026-12-11 — Schema 4 could not reference implicit RectTransforms

- **Failure:** Generic UGUI components such as ScrollRect and Slider require RectTransform-valued fields, but schema 4 only represented GameObject and explicitly declared Component references.
- **Root cause:** RectTransform is created implicitly for every UIW object and has no separate component ID, so those standard UGUI references had no representable JSON value.
- **Correction:** Added the typed `$transform` reference across document validation, review dependencies, and the Scene builder; the mission-control example uses it for scroll viewports/content and slider fill/handle targets.
- **Verification:** Source review only. Analyze/Build and interaction of the example remain manual Unity checks.
- **Prevention:** Before claiming generic Unity component composition, enumerate the destination field types used by common UGUI components and ensure each reference type has an explicit, validated representation.

## 2026-12-11 — Schema 4 example used a non-existent Text font-size field

- **Failure:** Preflight reported UIW2101 for `objects[1].components[0].properties[1]` because `UnityEngine.UI.Text` had no serialized field path named `m_FontSize`.
- **Root cause:** The example treated the Inspector's Font Size setting as a root-level field. Current uGUI stores font settings in the serialized `m_FontData` structure, so the path is `m_FontData.m_FontSize`.
- **Correction:** Updated the Schema4Draft example and its content revision to `1.0.1`, and corrected the documented migration mapping.
- **Verification:** Source review and `git diff --check` only. The example still needs to be re-analyzed and built in the user's Unity project.
- **Prevention:** Use Unity `SerializedObject.FindProperty` paths as exposed by the target package/version, not inferred names from Inspector labels or public C# properties.

## 2026-12-11 — Schema 4 preflight used a shadowed local name

- **Failure:** Unity compilation reported CS0136 because the scene-reference branch declared `targetComponent` even though that name was already used in an enclosing schema 4 event-analysis scope.
- **Root cause:** A local added to validate a scene-assigned event target reused a name already declared in the same C# declaration space.
- **Correction:** Renamed the branch-local variable to `assignedTargetComponent` so its purpose and scope are distinct.
- **Verification:** Source inspection and `git diff --check`; Unity recompilation still needs confirmation in the Editor.
- **Prevention:** When adding locals inside branches or nested scopes, inspect enclosing declarations for name collisions and recompile in Unity after Editor code changes.

## 2026-12-10 — GameObject icons blended into the light hierarchy

- **Failure:** The GameObject icon was difficult to distinguish from the hierarchy background in Unity's light Editor theme.
- **Root cause:** The default Editor icon texture was used without a light-theme contrast adjustment.
- **Correction:** Applied a restrained dark tint to hierarchy GameObject and Canvas icons in the light theme; kept the dark theme untinted.
- **Verification:** Source review and `git diff --check` only. Unity light/dark visual verification remains with the user.
- **Prevention:** Check custom hierarchy icons against both Unity Editor themes, especially low-contrast built-in glyphs.

## 2026-12-10 — Inspector action tint pulled focus from the preview

- **Failure:** Add/Update colors and a tinted background were applied to the Inspector's Change field as well as the hierarchy, making the Inspector action look like an unrelated callout.
- **Root cause:** I interpreted the request for status colors as applying them to every presentation of the operation.
- **Correction:** Removed semantic coloring from the Inspector Change value; Add/Update colors remain only on the hierarchy status labels.
- **Verification:** Source review and `git diff --check` only. The user will visually check dark and light Editor themes.
- **Prevention:** Keep hierarchy scan colors scoped to hierarchy rows unless the user requests colored Inspector values.

## 2026-12-10 — Inspector action color and build completion were hard to scan

- **Failure:** Add/Update were only differentiated by text color in the Change value, the Inspector heading lacked Unity's familiar icon, and successful build windows stayed open like failed builds.
- **Root cause:** The Inspector action reused the generic property field surface, and the progress window treated every terminal result as a manual-close state.
- **Correction:** Added a theme-aware tinted field for Add/Update, the built-in Inspector icon, and a 1.2-second auto-close only for successful builds.
- **Verification:** Source review and `git diff --check` only. Unity compile, icon rendering, theme contrast, and success/failure window behavior need Editor verification.
- **Prevention:** Keep success and failure completion behavior distinct; preserve the failure report, and use native theme-aware controls for Editor status cues.

## 2026-12-10 — Add and Update states were not visually distinguishable

- **Failure:** Hierarchy rows and the Inspector used neutral text for Add and Update, so users had to read each status instead of scanning the plan.
- **Root cause:** The existing semantic status palette was only used for diagnostics and summary badges, not for planned operation actions.
- **Correction:** Reused the theme-aware success tone for Add and warning tone for Update in both locations. Right-aligned the Inspector's concise `Read only` label.
- **Verification:** Source review and `git diff --check` only; visual contrast needs Unity Editor review in light and dark themes.
- **Prevention:** Reuse semantic status tones consistently across the hierarchy and Inspector, and verify both themes before claiming visual completion.

## 2026-12-10 — Selection count was detached from the hierarchy

- **Failure:** The count sat beneath the selection toolbar as a standalone sentence, so it looked like another description instead of a hierarchy status.
- **Root cause:** The count was placed beside the controls that change selection rather than beside the hierarchy it summarizes, and included unnecessary wording.
- **Correction:** Moved it to the right side of the `UI Hierarchy` title row as a short fraction. Set a 480 × 520 minimum window size so the review layout has a usable lower bound.
- **Verification:** Source review and `git diff --check` only. Unity visual review of alignment and resizing remains pending.
- **Prevention:** Place compact counts next to the section they summarize and define the EditorWindow minimum from the actual pane/footer layout.

## 2026-12-10 — Selection count looked like clipped build progress

- **Failure:** The selection summary rendered as a blue progress bar that stopped at an arbitrary width, making it look clipped and like build progress.
- **Root cause:** I treated selection coverage as a progress percentage and constrained the bar width without seeing the resulting Unity rendering.
- **Correction:** Removed the progress bar and kept a concise included/total label. The existing Select All checkbox continues to communicate all, partial, or no selection.
- **Verification:** Confirmed the supplied Unity screenshot shows the width-limited bar; source diff validation only after the correction. The corrected window needs a Unity visual check.
- **Prevention:** Do not use progress controls for static selection summaries. Use rendered evidence before choosing a custom width for Editor controls.

## 2026-12-10 — Review header repeated guidance and hierarchy labels

- **Failure:** The analyzed window placed a full instruction and an analysis read-only sentence beneath a readiness card, repeated diagnostic and change counts across badges, foldout headings, and the selection meter, then used both `UI hierarchy and changes` and `UI Hierarchy` for nested section titles.
- **Root cause:** First-run guidance remained visible after analysis, and the foldout title described the content pane instead of its review task.
- **Correction:** Removed the redundant analyzed-state instruction, reduced the scene note to the target name, renamed the foldout `Review changes`, removed repeated counts from headings/badges, and constrained the selection meter width.
- **Verification:** Source and diff review only. The updated layout has not been rendered in Unity in this turn.
- **Prevention:** Review the entire information hierarchy from window title through content pane, and remove instructions once the current state and controls already communicate the next step.

## 2026-12-09 — Deprecated GenericDropdownMenu overload

- **Failure:** Unity emitted CS0618 for `GenericDropdownMenu.DropDown(Rect, VisualElement, bool)`.
- **Root cause:** The menu used the older anchored-width overload instead of the current sizing-mode API available in the host Unity 6000.3 version.
- **Correction:** Switched to `DropDown(Rect, VisualElement, DropdownMenuSizeMode.Auto)`, preserving the button anchor width while allowing longer group labels to fit.
- **Verification:** Checked the 6000.3 API documentation and ran `git diff --check`; Unity compilation still needs confirmation.
- **Prevention:** Verify Editor API signatures against the host Unity version when adding UI Toolkit calls, and address deprecation warnings before considering the feature complete.

## 2026-12-09 — Selection summary repeated counts and obscured group selection

- **Failure:** The review heading and a long paragraph repeated object/change counts, while the group selector's flat toolbar appearance made it easy to miss.
- **Root cause:** The count was presented as static prose instead of a single selection-state indicator, and a toolbar menu looked like secondary toolbar text.
- **Correction:** Removed counts from the heading, replaced the paragraph with a compact included-changes meter, and presented group selection as a labeled button opening a native dropdown.
- **Verification:** Source/diff review only. Unity compilation and rendered review remain for manual Editor verification.
- **Prevention:** Show each changing count once, pair it with the selection control it describes, and verify action affordance in Unity at normal and docked sizes.

## 2026-12-09 — Review and copy controls looked detached from their context

- **Failure:** The group selector looked hidden/flat, and copy actions looked like isolated square or toolbar fragments. The report-level copy action appeared before the diagnostic content it applied to.
- **Root cause:** Toolbar controls were placed in ordinary content containers, and actions were laid out independently of their associated details.
- **Correction:** Put the group menu in a native `Toolbar`; use standard labeled buttons; place selected-issue copy inside the detail section and whole-report/build-log actions at the lower right after their content.
- **Verification:** Source/layout review and diff checks only. The actual Unity Editor appearance has not been visually checked; the user must review the diagnostics section, hierarchy toolbar, and completed build window at normal and docked sizes.
- **Prevention:** Follow native Unity control context, keep actions next to the content they affect, and request a rendered Editor review before claiming layout completion.

## 2026-12-09 — Build progress window could not resolve ToolbarButton

- **Failure:** Unity reported that `ToolbarButton` could not be found in `UIWBuildProgressWindow.cs`.
- **Root cause:** The copy-result control belongs to `UnityEditor.UIElements`, but that namespace was not imported in the build progress window.
- **Correction:** Added the explicit `using UnityEditor.UIElements;` import.
- **Verification:** Static diff validation only. Unity recompilation must be confirmed in the Editor.
- **Prevention:** When adding UI Toolkit Editor controls, confirm their owning namespace and import it in each Editor source file that uses them.

## 2026-12-09 — Schema 4 accepted incomplete references and expensive hierarchy checks

- **Failure:** The schema 4 parser did not fully validate Canvas/scaler settings, scene-reference declarations, event endpoints, and typed references in component values. Hierarchy validation could repeatedly walk the same parent chain. A single assembly inspection exception could also stop component type indexing.
- **Root cause:** The draft JSON schema had more structure than the runtime semantic validator enforced, the hierarchy pass was written as independent ancestry walks, and assembly type scanning only handled `ReflectionTypeLoadException`.
- **Correction:** Added semantic checks with field-specific errors, memoized hierarchy ancestry, Unity float/int representability constraints shared with the schema, and per-assembly failure isolation with a missing-type diagnostic hint.
- **Verification:** Static source/schema review and diff checks only. Unity compilation and Editor validation remain for the user to perform.
- **Prevention:** Keep runtime validation aligned with the schema, test missing/mismatched references and malformed nested values, bound graph work by document size, and isolate failures from optional third-party assemblies.

## 2026-12-09 — Review could fail on stale or malformed Editor data

- **Failure:** One unreadable project asset, an invalid hierarchy ID, a stale Sprite, or an exception during Undo rollback could interrupt review/build cleanup.
- **Root cause:** UI construction assumed every discovered asset and planned operation stayed valid after analysis, and rollback happened before the progress window reset its static running state.
- **Correction:** Added per-asset scan isolation/notices, omitted unkeyable invalid-ID rows, guarded row binding and list indexing, reloaded Sprite references when clicked, caught pre-build preparation failures, and put build state cleanup ahead of callback delivery even if Undo reports failure.
- **Verification:** Static review and `git diff --check` only. Unity Editor compile, malformed-document scenarios, stale-asset click, successful build, cancellation, and rollback must be checked manually by the user.
- **Prevention:** Revalidate before scene mutation, handle external Unity objects as staleable references, isolate failures to the affected row/asset, and always restore global/static state in cleanup paths.

## 2026-12-09 — Inspector asset and component values were hard to identify

- **Failure:** The Source Image preview showed only an asset path, colors required reading RGBA numbers, and generic component icons could look like blank file icons.
- **Root cause:** The Inspector preview treated references and colors as plain strings and requested a generic `Component` icon for dependency rows instead of resolving the actual component type.
- **Correction:** Added a Sprite thumbnail/name control that selects and pings the asset, a color swatch next to exact channel values, type-specific Unity thumbnails with a script-icon fallback, and required-component type resolution.
- **Verification:** Static source review and `git diff --check` only. Unity compilation, appearance, and Project-window ping behavior must be checked manually in the Editor.
- **Prevention:** Render Unity asset references as navigable controls and represent visual values visually as well as numerically. Use the resolved Unity type for component icons; do not label a generic file icon as a specific component.

## 2026-12-07 — Review splitter panes did not resize or fill the workspace

- **Failure:** The Inspector and hierarchy behaved as if they had fixed dimensions, the divider was hard to resize, and the Inspector stopped above the bottom of its available area. Required-component/dependency information also occupied space permanently.
- **Root cause:** Both `TwoPaneSplitView` children were assigned `flexGrow = 1`, conflicting with Unity's fixed-pane/flexible-pane sizing model. Selection status followed the split, and minimum dimensions were applied inconsistently. Required information was rendered as always-visible headings rather than collapsible Inspector sections.
- **Correction:** Only the flexible Inspector pane grows; the hierarchy pane has explicit minimum dimensions and no maximum, while the Inspector preserves its own minimum. Selection/dependency status now precedes the split, which fills the remaining review area above Build. Required components, required changes, and dependents use collapsed-by-default icon foldouts.
- **Verification:** Source review only. Unity compilation, drag resizing, pane bounds, docking, and foldout behavior must be checked manually in the Editor.
- **Prevention:** Follow Unity's `TwoPaneSplitView` fixed/flexible pane model, constrain minimum sizes without unnecessary maximums, and inspect the final window while docked and resized.

## 2026-12-07 — Inspector preview used boilerplate and forced a wide split

- **Failure:** The preview included generic text such as “Unity Button sends click events,” and a fixed side-by-side split plus a forced minimum window size made the review crowded when docked.
- **Root cause:** The design described Unity behavior instead of reporting values present in the document/build plan, and assumed the window would remain floating and wide.
- **Correction:** Removed the forced minimum size, added a width-responsive split that stacks panes when narrow and restores side-by-side panes when wide, and changed Inspector rows to show configured values. The Button now reports the specific document state for UnityEvent bindings instead of explaining generic click dispatch.
- **Verification:** Source review only. Unity compilation, docking, pane switching, divider persistence, and Inspector visual review must be checked manually in the Editor.
- **Prevention:** Design for docked and narrow windows; don't enlarge the default window to compensate for a layout problem. Keep Inspector content tied to document/planner evidence and omit standard-behavior filler.

## 2026-12-06 — Hierarchy icon scaling enum blocked compilation

- **Failure:** Unity reported that `UnityEngine.UIElements.ScaleMode` does not exist at the hierarchy icon setup line.
- **Root cause:** I added an unnecessary explicit scale-mode assignment for a square 16×16 GameObject icon and relied on an incorrect namespace qualification. This created a compile dependency the icon did not need.
- **Correction:** Removed the scale-mode override; the icon is square and can use the Image control's default scaling behavior.
- **Verification:** Source-level correction only. Unity recompilation must be confirmed by the user in the Editor.
- **Prevention:** Do not add optional style/API assignments for fixed-size square icons. When an API setting is required, confirm the exact type in the target Editor's assembly instead of inferring its namespace from a similarly named API.

## 2026-12-04 — Document selection showed unrelated text assets

- **Failure:** The document field used `ObjectField<TextAsset>`, so Unity's object picker offered every imported text asset, including unrelated `.txt` and JSON files.
- **Root cause:** The field filtered by Unity object type only; it had no extension or UIW format filter.
- **Correction:** Replaced it with a searchable UI Toolkit popup backed by `AssetDatabase`, filtered to `.json` TextAssets carrying the UIW `format` marker. The list shows the asset path and still includes malformed UIW documents for preflight diagnostics.
- **Verification:** Source-level review only. Unity compilation, popup behavior, and the displayed asset list still need manual Editor review.
- **Prevention:** Use a format-aware selector for document assets. Keep candidate filtering lightweight and preserve invalid documents when the user's goal is to receive diagnostics.

## 2026-12-04 — Change review wording and Inspector layout needed another pass

- **Failure:** The initial action still said “Analyze UI,” the review list repeated obvious instructions, property details could show horizontal scrolling, and the Inspector used more spacing than needed to show the change hierarchy.
- **Root cause:** The workflow label described an internal step instead of the user's next action; long property rows were not explicitly constrained, and the selected-change view used a generic “Change” section plus duplicate action/summary rows.
- **Correction:** Changed the first action to “Proceed to Review” (and “Re-analyze” after analysis), removed the group instruction text, turned off horizontal scrolling for the review/property lists, and organized details under GameObject, Rect Transform, component settings, properties, and related changes.
- **Verification:** Source-level review only. Unity compilation and actual Editor layout still require the user to inspect the window at normal and narrow sizes.
- **Prevention:** Use labels that say what happens next, use familiar Unity object/component terms, let text wrap in Inspector-style rows, and keep only necessary guidance adjacent to the decision.

## 2026-12-04 — Expanded change details overflowed the Editor window

- **Failure:** The Inspector-style detail region could grow beyond the visible window and push other review categories out of view; long values could also resist shrinking to the available width.
- **Root cause:** The window had no shared scroll region for expandable review content, while the detail container was explicitly non-shrinking and row content had no minimum-width constraints.
- **Correction:** Added a bounded vertical scroll area for workflow/review content, kept Build actions in a fixed footer, and allowed detail and related-change rows to fit the available width.
- **Verification:** Source layout was inspected. Unity compilation and visual behavior at different window sizes have not yet been checked in the Editor.
- **Prevention:** Keep document-controlled or expandable UI inside a bounded scroll region. Review Editor windows at narrow and short dimensions and set flex children to `minWidth = 0` where they need to shrink.

## 2026-12-04 — First-run review workflow was hard to understand

- **Failure:** Returning to the tool as a new customer, the user could not tell what “Diagnostics,” “Document Hierarchy,” “Proposed Changes,” generic Step 1/2 instructions, and the technical detail area meant or which action to take next.
- **Root cause:** The window gave several equally prominent internal views before establishing the user's task. It exposed analysis jargon and technical identifiers before showing a simple scene-change review.
- **Correction:** Reordered the flow around choosing a UI document, analyzing, reviewing the changes to apply to the scene, and building the selected changes. Renamed the main sections in Unity terms, made hierarchy secondary, and moved issue codes/paths behind on-demand details.
- **Prevention:** Review the window as a first-time Unity customer. The first screen must say what asset to choose and what Analyze does; after analysis, the change list is primary and every selection/dependency has a plain-language explanation. Ask the user to inspect the actual Unity window after source changes; do not claim the visual redesign is verified from code alone.
- **Verification:** Source edits are complete. Unity compilation, rendered layout, wrapping, foldout states, and selection behavior still need manual Editor review.

## 2026-12-04 — Change detail read as a generic text blob

- **Failure:** The selected-change area combined a generic summary, target, dependency names, and raw technical details into one undifferentiated text region. It did not show the actual planned layout or configured property values as an Inspector would.
- **Root cause:** The view rendered the analyzer's summary strings directly instead of presenting the structured document fields that the analyzer had already validated.
- **Correction:** Reorganized the detail view into Change, Object, Layout, Appearance, component-specific settings, Properties, Required changes, and Used by sections. Custom component property paths and configured values are read from the selected element's JSON configuration and shown in a virtualized list. IDs/raw source remain collapsed.
- **Prevention:** Design selected-change detail as labeled Inspector rows, use familiar Unity terms, and keep technical identifiers out of the explanation. Confirm the rendered panel in Unity at normal and narrow window sizes before calling the UX verified.
- **Verification:** Source-level review only. Unity compilation, layout, property-value display, linked dependency navigation, and narrow-window wrapping still require manual Editor review.

## 2026-11-06 — Editor Build window namespace compile errors

- **Failure:** Unity reported CS0104 for `Button` (ambiguous between UGUI and UI Toolkit) and CS0246 for `ObjectField` (type not found) in `Editor/UIWBuildWindow.cs`.
- **Root cause:** The Editor script imported both `UnityEngine.UI` and `UnityEngine.UIElements`, so the shared `Button` name was ambiguous. It omitted `UnityEditor.UIElements`, where the Editor-only `ObjectField` control is defined. The file was not compiled in Unity before it was presented.
- **Correction:** Import `UnityEditor.UIElements`; alias `UnityEngine.UI` as `UGUI` and qualify CanvasScaler/GraphicRaycaster; retain UI Toolkit `Button` unambiguously.
- **Verification:** Source inspection confirms the relevant namespaces and component references are now disambiguated. A Unity recompilation has not yet been run.
- **Prevention:** Check control namespaces against the installed Unity API and compile Editor scripts in Unity before claiming the Editor workflow is verified. When UGUI and UI Toolkit coexist in one Editor file, use an explicit alias or fully qualified names.

## 2026-11-06 — Script binder Assembly type ambiguity

- **Failure:** Unity reported CS0104 for `Assembly` in `Editor/UIWScriptBinder.cs`, ambiguous between `UnityEditor.Compilation.Assembly` and `System.Reflection.Assembly`.
- **Root cause:** Adding `using UnityEditor.Compilation` for player-assembly validation introduced a second common type name into a file that already imported `System.Reflection`.
- **Correction:** Added a `ReflectionAssembly` alias and used it for reflection assembly references and the editor-only assembly check.
- **Verification:** Unity's Editor log caught the error during script compilation. After the alias correction, both runtime and Editor sources compiled with Unity 6000.3.16f1's Roslyn compiler and the project's generated Unity reference assemblies.
- **Prevention:** When Editor code imports framework namespaces with overlapping type names, alias the intended type at the import instead of relying on import order or compiler inference.

## 2026-11-06 — Serialized scene path field warning

- **Failure:** A direct Unity C# compile reported CS0649 for `UIWSceneReference.scenePath` because it is assigned through Unity serialization rather than ordinary C# code.
- **Root cause:** The serialized helper was a struct with an uninitialized private serialized field, so the compiler could not see the Editor binder/Unity serializer assignment.
- **Correction:** Changed the helper to a serializable reference class and initialized its path to `string.Empty`; the sample component initializes its helper instance.
- **Verification:** Runtime sources compiled with Unity 6000.3.16f1's Roslyn compiler and project references without warnings after the initialization change.
- **Prevention:** Initialize private serialized helper fields when possible, and compile with the target Unity compiler to catch warnings that ordinary static inspection misses.

## 2026-11-06 — Example serialized bool field warning

- **Failure:** The Unity Roslyn verification compile reported CS0649 for `UIWDemoActionButton.disableAfterClick`.
- **Root cause:** The field is configured through Unity serialization by the JSON Build binder, so ordinary C# analysis did not see an assignment.
- **Correction:** Initialized the serialized bool to `false`, preserving its intended default while making the default explicit to both Unity and the compiler.
- **Verification:** Recompiled the runtime and example script with Unity 6000.3.16f1's Roslyn compiler after the change; no warning remained.
- **Prevention:** Give serialized example fields explicit defaults when they have a natural default, then compile with the target Unity compiler.

The initial audit found no earlier product-code mistakes; the empty package folder was project status, not a code defect.

## 2026-11-06 — Dashboard backdrop rejected as an unlabeled button

- **Failure:** Building `ComplexDashboard.json` failed validation with “Button '…' has no label text.”
- **Root cause:** The full-screen colored backdrop was modeled as a Button to use its Image graphic, but its whitespace-only label was intentionally blank and the validator rejects blank Button labels.
- **Initial correction:** A temporary `hideLabel` option fixed the dashboard document, but kept its background modeled as a Button.
- **Final correction:** Version 1.3.0 allows Button labels to be empty and adds a separate Sprite-backed Image element. The dashboard backdrop is now an Image, not a Button.
- **Verification:** Parsed and checked the updated 33-element document, confirmed unique IDs, Sprite paths, and parent-before-child order; `git diff --check` passed. Runtime plus example sources and Editor sources compiled with Unity 6000.3.16f1's Roslyn compiler and generated project references. The Unity Build window and Play Mode have not been run.
- **Prevention:** Keep interaction and display concerns separate: Buttons may have optional visuals/text, and decorative artwork should use Image elements.

When adding an entry, include the date, observed failure, root cause, correction, verification performed, and a concrete prevention rule. Do not record speculative risks as discovered errors.

## 2026-11-09 — Build progress window could not resolve Scene

- **Failure:** Unity reported CS0246 for `Scene` at both the target-scene field and `StartBuild` parameter in `Editor/UIWBuildProgressWindow.cs`.
- **Root cause:** The new progress window imported `UnityEditor.SceneManagement` for `EditorSceneManager`, but omitted `UnityEngine.SceneManagement`, which defines the `Scene` struct.
- **Correction:** Added `using UnityEngine.SceneManagement;`.
- **Verification:** The compiler diagnostics identified the unresolved type and exact file. The namespace import is now present; Unity recompilation has not yet been confirmed.
- **Prevention:** When adding Unity scene APIs, verify whether each referenced type belongs to `UnityEngine.SceneManagement` or `UnityEditor.SceneManagement`; importing the Editor namespace does not import the runtime scene types.

## 2026-11-09 — IMGUI skin access threw from UI Toolkit CreateGUI

- **Failure:** Opening the analyzer raised `ArgumentException: You can only call GUI functions from inside OnGUI` at `UIWPreflightWindow.CreateGUI`.
- **Root cause:** The primary Analyze button styling read `GUI.skin.settings.selectionColor`, an IMGUI API, from a UI Toolkit lifecycle callback.
- **Correction:** Removed the `GUI.skin` lookup and explicit button foreground/background colors. The button now uses Unity's native UI Toolkit theme styling plus increased size and bold text.
- **Verification:** The exception stack identifies the failing access. The call was removed; Unity Editor recompilation and window opening still need user confirmation.
- **Prevention:** Keep UI Toolkit callbacks on UI Toolkit APIs; do not access `GUI`/`GUI.skin` outside `OnGUI`.

## 2026-11-08 — Analysis command did not open a report window

- **Failure:** The user reported that the analysis menu item did not open and asked for an in-window report instead of Console output.
- **Root cause:** The Phase 2 entry point was implemented as an immediate menu command that analyzed the current selection, wrote the report to the Console, and showed only a short dialog. That did not provide the expected persistent, reviewable analysis window.
- **Correction:** Changed the menu action to open a dedicated UI Toolkit EditorWindow with a document picker, explicit Analyze action, structured diagnostic and operation cards, and per-error/Copy All Errors clipboard controls. Removed Console report/exception logging from this workflow.
- **Verification:** Source and documentation were updated. Unity Editor compilation and interaction have not yet been run; the user must confirm the window opens and clipboard behavior works in Unity.
- **Prevention:** When a feature is described as a review/report workflow, open a persistent Editor window and render the result there; do not assume a Console command plus dialog satisfies that workflow.

## 2026-11-08 — Unity rejected generated Editor script metadata

- **Failure:** Unity reported YAML parse failures and invalid/missing GUID warnings for `UIWPreflight.cs.meta`, `UIWPreflightCommand.cs.meta`, and `UIWPreflightWindow.cs.meta`.
- **Root cause:** I hand-authored full `MonoImporter` metadata tails instead of matching the package's existing minimal script metadata. Unity's parser reported a mapping error at line 11, then could not read the GUID. The exact parser token it rejected is not identified beyond that line-level error.
- **Correction:** Replaced the three new metadata files with the same minimal `fileFormatVersion` + `guid` format used by the existing Editor C# scripts in this package. The GUID values were preserved.
- **Verification:** Unity Console errors identified these exact three paths. The files were corrected; Unity reimport/Console confirmation remains for the user because it must be checked in the Editor.
- **Prevention:** Match existing Unity-generated `.meta` conventions in the target project and avoid hand-authoring optional importer blocks unless Unity has produced that exact structure successfully.

## 2026-11-08 — Preflight compile missed a System.Text import

- **Failure:** Unity reported CS0246 for `StringBuilder` in `Editor/UIWPreflight.cs` after the report-window refactor.
- **Root cause:** I removed `using System.Text` while deleting the old console report formatter, but the preflight still used `StringBuilder` to bound the unmatched-object summary.
- **Correction:** Restored `using System.Text`.
- **Verification:** The Unity compiler error identifies the missing namespace. The source correction is in place; Unity recompilation still needs confirmation.
- **Prevention:** After removing a feature method/import, search the full file for remaining uses of its types before considering the refactor complete.

## 2026-11-09 — Review details rendered as a horizontal HelpBox strip

- **Failure:** The user screenshot showed the selected-change detail area taking most of the window height while placing the title, description, target, and dependency text in one horizontal line. A redundant Deselect All button was also shown beside the Select All toggle.
- **Root cause:** The custom detail container reused the `unity-help-box` class, whose built-in icon/message layout is intended for HelpBox content rather than a vertical inspector. Its flex behavior was not visually verified in Unity. The bulk-selection control also duplicated the toggle's off state.
- **Correction:** Removed the HelpBox class, explicitly set vertical content flow and wrapped full-width labels, removed Deselect All, and retained one bidirectional mixed-state Select All toggle. Added concrete visual-review rules to this file's companion `AGENTS.md`.
- **Verification:** Source was adjusted against the user's screenshot. Unity Editor rendering has not been verified in this turn; the user must confirm the compact inspector layout and toggle behavior.
- **Prevention:** Visually inspect custom UI Toolkit containers at realistic window sizes. Do not reuse USS classes without checking their layout semantics; keep inspector fields vertically stacked and wrapped, and avoid duplicate bulk-selection controls.

## 2026-11-06 — Closed UI element catalog blocked third-party controls

- **Failure:** The UIW document could only select hard-coded Text/Button/Image element types; third-party widgets could not be described as UI elements even though a separate MonoBehaviour binder existed.
- **Root cause:** Rendering element kind and component composition were coupled to a closed `type` whitelist, while script binding only accepted MonoBehaviours and a narrow field set.
- **Correction:** Schema version 3 adds generic RectTransform `Node` elements and a component list that accepts concrete runtime `Component` types, expands serialized property kinds, and preserves prior script entries and convenience element types.
- **Verification:** Runtime and Editor sources compiled with Unity 6000.3.16f1 Roslyn references; the 37-element schema 3 dashboard JSON was checked for component entries/references, unique IDs, valid hierarchy, and asset paths. The Unity Build window/third-party package integration has not yet been exercised.
- **Prevention:** Model UI as GameObjects plus composable Unity components. Keep convenience presets optional; do not make the core schema depend on an exhaustive catalog of package-specific controls.

## 2026-11-06 — Dashboard Sprite rejected by Unity importer

- **Failure:** Build preflight could not load `UIWWhitePixel.png` as a Sprite. Unity's Editor log reported `IDAT: CRC error` and failed to create the asset.
- **Root cause:** The hand-authored base64 PNG had a corrupt image-data checksum; a permissive image reader had accepted it, but Unity's FreeImage importer correctly rejected it.
- **Correction:** Re-created the 1×1 white PNG with System.Drawing's PNG encoder and advanced the dashboard content revision to `1.4.1`.
- **Verification:** System.Drawing reopened the re-encoded PNG as a 1×1 image, and the Unity Editor log shows the same asset imported successfully after the rewrite. The Sprite importer metadata and JSON asset path were retained. Build UI has not yet been rerun.
- **Prevention:** Validate generated binary images with the target application's importer or a strict decoder; successful opening by one image library does not guarantee Unity accepts the file.
