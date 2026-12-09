# UIWeaver

**Document-driven native UI for Unity.**

UIWeaver turns a structured UIW document into native uGUI. Review the proposed Scene changes in the Editor, choose what to apply, then build with Unity Undo available.

| Input | Output | Build control |
| --- | --- | --- |
| UIW JSON document | Native uGUI GameObjects and Components | Review first; apply selected changes only |

> **Development status:**<br>
> This is an **early development version, not a final release**. Bugs, incomplete features, and compatibility issues are expected; the tool has not been verified as production-ready. The review planner and Scene builder currently support UIW schema versions **1–3**. Schema 4 can be parsed and validated, but cannot yet be reviewed or built. The currently checked host setup is Unity **6000.3.16f1** with UGUI **2.0.0**; broader compatibility has not been verified.

## Get started

1. Add the `UI Furnace Weaver` folder under your Unity project's `Assets` directory and wait for Unity to import it.
2. Open **Tools → UI Weaver → Document Builder**.
3. Select a UIW JSON document and choose **Proceed to Review**. This step does not modify the Scene.
4. Review the UI hierarchy and proposed changes. Select the groups or individual changes to include.
5. Choose **Build selected changes**. The result stays unsaved in the Scene and can be reverted with Unity Undo.

**Try the dashboard:** open [`Examples/ComplexDashboard.json`](Examples/ComplexDashboard.json) and follow the [examples guide](Examples/README.md).

## What it supports today

| Area | Current support |
| --- | --- |
| UI documents | JSON UIW documents using schema versions 1–3 |
| UI hierarchy | Nested elements, text, images, buttons, generic nodes, and named build groups |
| Components | Compatible compiled runtime Components and the serialized field shapes supported by the current binder |
| Review | Read-only analysis, hierarchy preview, diagnostics, and selectable proposed changes |
| Scene changes | Selected changes, Unity Undo, cancellable build progress; Scene saving remains your choice |
| Input setup | Uses the project's existing setup; UIWeaver does not install packages or select an input backend |

Compatible third-party Components can use the generic component path when they are already compiled in the project and their required objects and serialized values can be represented. See [component binding](Documentation~/SCRIPT_BINDING.md) for current limits. Prefab-only setup and unsupported serialization may need a package-specific adapter.

## Format and compatibility

UIW documents are JSON files with a format marker, a `schemaVersion`, and a content `version`. `schemaVersion` identifies the document structure; `version` tracks revisions to that interface. The package [change log](CHANGELOG.md) is separate from each document.

Schema 4 describes the planned generic object/component model, including full RectTransforms and Canvas settings. These features are **not available through Build yet**. See the [document format reference](Documentation~/DOCUMENT_FORMAT.md) and [JSON Schema](UIW.schema.json).

## Current limits

- The current builder uses one Screen Space Overlay Canvas and the schema 1–3 layout model.
- Full anchor/pivot configuration, responsive CanvasScaler options, multiple or nested Canvases, and layout-driven structures await schema 4 implementation.
- Generic component configuration supports selected Unity-serialized field shapes. A document cannot compile C# source, invoke arbitrary methods, or access non-serialized runtime state.
- Existing UI export, reverse UI-to-document translation, and scoped document updates are future work after the forward builder is stable.

## Documentation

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
