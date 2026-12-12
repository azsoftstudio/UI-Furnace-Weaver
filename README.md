# UIWeaver — AI-Friendly Unity UI Prototyping from JSON

**Create native Unity uGUI from structured data, review the Scene changes, and iterate without hand-building every object.**

UIWeaver is a Unity Editor bridge from supported UIW JSON documents to native uGUI. More than a Unity UI generator from JSON, it provides a review-first prototyping loop: translate a structured design into familiar GameObjects and Components, inspect the proposed hierarchy and Scene changes, and build only what you choose. Documents can be written by hand or drafted with an AI assistant; AI is optional.

| Input | Output | Build control |
| --- | --- | --- |
| UIW JSON document | Native uGUI GameObjects and Components | Review first; apply selected changes only |

> **Development status:**<br>
> This is an **early development version, not a final release**. Bugs, incomplete features, and compatibility issues are expected; the tool has not been verified as production-ready. The review planner and Scene builder accept schema versions **1–4**. Schema 4 support is an initial translator implementation and still has documented serialization and migration limits. The currently checked host setup is Unity **6000.3.16f1** with UGUI **2.0.0**; broader compatibility has not been verified.

## From AI-generated UI ideas to Unity prototypes

Ask an AI assistant to draft a UIW JSON document for a menu, HUD, settings screen, dashboard, or another interface. UIWeaver translates supported documents into native uGUI and presents the proposed Scene changes before anything is built. This can reduce repetitive object setup and shorten the loop from idea to a working prototype.

Structured documents also make it easier to revise a prompt or layout and explore alternate concepts. Keep different concepts in separate UIW documents and review/build them in Unity; a dedicated side-by-side comparison view and temporary preview workflow are not available yet. You can author the same documents without AI.

## Install and build a Unity UI

1. Add the `UI Furnace Weaver` folder under your Unity project's `Assets` directory and wait for Unity to import it.
2. Open **Tools → UI Weaver → Document Builder**.
3. Select a UIW JSON document and choose **Proceed to Review**. This step does not modify the Scene.
4. Review the UI hierarchy and proposed changes. Select the groups or individual changes to include.
5. Choose **Build selected changes**. The result stays unsaved in the Scene and can be reverted with Unity Undo.

**Try the dashboard:** open [`Examples/ComplexDashboard.json`](Examples/ComplexDashboard.json) and follow the [examples guide](Examples/README.md).

## Unity uGUI generation features

| Area | Current support |
| --- | --- |
| UI documents | JSON UIW documents using schema versions 1–4 |
| UI hierarchy | Schema 4 object trees, nested/multiple Canvases, full RectTransforms, plus legacy schema 1–3 elements |
| Components | Compiled runtime Components with supported Unity-serialized fields; see the binder limits |
| Review | Read-only analysis, hierarchy preview, diagnostics, and selectable proposed changes |
| Scene changes | Selected changes, Unity Undo, cancellable build progress; Scene saving remains your choice |
| Input setup | Uses the project's existing setup; UIWeaver does not install packages or select an input backend |

Compatible third-party Components can use the generic component path when they are already compiled in the project and their required objects and serialized values can be represented. See [component binding](Documentation~/SCRIPT_BINDING.md) for current limits. Prefab-only setup and unsupported serialization may need a package-specific adapter.

## UIW JSON format and Unity compatibility

UIW documents are JSON files with a format marker, a `schemaVersion`, and a content `version`. `schemaVersion` identifies the document structure; `version` tracks revisions to that interface. The package [change log](CHANGELOG.md) is separate from each document.

Schema 4 is the generic object/component document model. The review and Build flow now handles hierarchy, RectTransforms, multiple/nested Canvases, Canvas settings, supported serialized values/references (including GameObject, RectTransform, Component, asset, and Scene references), and declarative UnityEvent listeners. Try the complex [responsive Mission Control example](Examples/Schema4MissionControl.json). Schema 4 does not yet migrate schemas 1–3, support every Unity serialization feature, or provide arbitrary prefab/custom-serializer workflows. See the [document format reference](Documentation~/DOCUMENT_FORMAT.md) and [JSON Schema](UIW.schema.json).

## Current feature limits

- Schema 1–3 retain their legacy layout model. Use schema 4 for multiple/nested Canvases, full anchor/pivot/offset transforms, responsive CanvasScaler settings, and generic object trees.
- Schema 4 migration from older documents, built-in layout-group authoring, and full UI serialization coverage are not yet available.
- Generic component configuration supports selected Unity-serialized field shapes. A document cannot compile C# source, invoke arbitrary methods, or access non-serialized runtime state.
- Existing UI export, reverse UI-to-document translation, and scoped document updates are future work after the forward builder is stable.

## UIWeaver documentation

- [Examples guide](Examples/README.md)
- [Document format](Documentation~/DOCUMENT_FORMAT.md)
- [Component binding](Documentation~/SCRIPT_BINDING.md)
- [JSON Schema](UIW.schema.json)
- [Change log](CHANGELOG.md)

<details>
<summary>Repository layout</summary>

- `Editor/` — analysis, review, and build tools.
- `Runtime/` — UIW document types and runtime-safe support code.
- `Examples/` — sample documents, assets, and a demo component.
- `Documentation~/` — technical references; Unity excludes this folder from asset import.
- `Development~/` — internal roadmap and maintenance notes; Unity excludes this folder from asset import.

</details>
