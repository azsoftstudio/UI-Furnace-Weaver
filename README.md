# UIWeaver

UIWeaver translates a UI document written with AI assistance into native Unity uGUI. You choose when to build: the Editor analyzes the document, shows the proposed Scene changes, and waits for you to review and select them.

AI is optional. UIWeaver does not connect to an AI service or run code from a document. It uses Unity components and scripts that are already available in your project.

> **Development status:** UIWeaver is under active development. The current Scene builder accepts UIW schema versions 1–3. Schema 4 has initial JSON parsing and structural-validation support, but is not yet supported by the review planner or builder. See [the roadmap](ROADMAP.md) for planned work.

## Current features

- Builds native uGUI objects from a UIW JSON document.
- Supports nested elements, text, images, buttons, and generic nodes.
- Can attach compatible compiled runtime components and configure the serialized fields supported by the current binder.
- Provides pre-build diagnostics and a selectable change review.
- Supports named `buildGroup` labels for selecting related changes.
- Applies selected changes with Unity Undo and a cancellable progress window. It does not save the Scene automatically.
- Leaves input-backend choice and package installation to the project owner.

Common controls and third-party components are not restricted to a UIWeaver preset list. A component must already compile in the project, and its required object hierarchy, dependencies, and configurable fields must be representable by the current document and binder. See [SCRIPT_BINDING.md](SCRIPT_BINDING.md) for field support details. Prefab-only setup, unsupported serialization, and other package-specific workflows may need an adapter and are not guaranteed by the generic component path.

## Requirements and compatibility

- Unity Editor with the uGUI package available.
- Referenced scripts, assets, and components must exist in the project and compile before building.
- The current host project is Unity 6000.3.16f1 with UGUI 2.0.0. A broader supported-version matrix has not yet been published; do not assume every Unity version or package workflow has been verified.

## Quick start

1. Add the `UI Furnace Weaver` folder to your Unity project's `Assets` directory and let Unity import it.
2. Open **Tools → UI Weaver → Document Builder**.
3. Choose a UIW JSON document and click **Analyze**. Analysis does not modify the Scene.
4. Review the proposed changes and select the groups or individual changes you want.
5. Click **Build selected changes**. Use Unity Undo to reverse a successful build; save the Scene when you are ready.

To try the included dashboard, use [`Examples/ComplexDashboard.json`](Examples/ComplexDashboard.json). The example uses an included Sprite and compiled demo component; see [`Examples/README.md`](Examples/README.md) for details.

## Document format

UIWeaver documents are JSON files with a UIW format marker, a `schemaVersion`, and a content `version`. These fields serve different purposes: the schema version identifies the document structure, while the content version tracks revisions to that UI. The package [change log](CHANGELOG.md) is a separate file; it is not stored inside each UIW document.

The current builder supports schemas 1–3. Schema 4 is the intended generic object/component format for features such as full RectTransforms, Canvas settings, multiple or nested Canvases, and broader serialized values. Those capabilities are not yet available through Build. Check [`DOCUMENT_FORMAT.md`](DOCUMENT_FORMAT.md) for the draft contract and its current status.

## Current limitations

- The builder currently creates or updates one Screen Space Overlay Canvas using the layout model available in schemas 1–3. Full anchor/pivot configuration, responsive CanvasScaler options, multiple/nested Canvases, and layout-driven structures are planned for schema 4 support.
- The review planner and builder do not yet execute schema 4 documents.
- Only supported Unity-serialized field shapes can be configured on generic components. JSON cannot compile or execute C# source, invoke arbitrary methods, or access non-serialized runtime state.
- Input integrations are project-selected. UIWeaver does not install packages, change project settings, or choose an input backend.
- Existing UI export, reverse UI-to-document translation, and scoped AI edits are future work after the forward builder is stable.

## Documentation

- [Examples](Examples/README.md)
- [Document format](DOCUMENT_FORMAT.md)
- [Serialized component field support](SCRIPT_BINDING.md)
- [Development roadmap](ROADMAP.md)
- [Change log](CHANGELOG.md)
