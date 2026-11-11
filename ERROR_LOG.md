# UIWeaver Error Log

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
