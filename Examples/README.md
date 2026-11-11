# UIWeaver Examples

## Document Builder review (Phase 3)

Open **Tools → UI Weaver → Document Builder**, select a schema 1–3 UIW JSON `TextAsset`, and click **Analyze**. The same window then shows the status, hierarchy, diagnostics, and proposed changes. Expand **Proposed Changes** to select a named `buildGroup` or individual ungrouped component changes. Group rows list their human-readable changes; IDs and raw operation data are under **Technical details**. Use **Copy Error** beside an error or **Copy All Errors** to paste diagnostics into an AI prompt. Analysis does not change the scene or write to the Console. The Build action is visible after analysis but remains disabled until Phase 4 implements reviewed-plan application. Schema 4 remains a design draft and is not accepted by the current parser.

`Schema4Draft.json` is a Phase 1 format-design example only. The current parser accepts schema versions 1–3, so do not select this draft in the Document Builder.

## Nebula Command Dashboard

1. Let Unity import `ComplexDashboard.json` and the scripts in `Examples/Runtime`.
2. Open **Tools → UI Weaver → Document Builder**, select `ComplexDashboard.json`, and click **Analyze**.
3. Expand **Proposed Changes** to inspect the named groups and individual component changes. This Phase 3 checkpoint is read-only; Build is not enabled yet.

The document describes a dark command dashboard with a header, navigation, mission card, fleet readiness cards, objectives, and footer. It exercises stable IDs, nested parent/child elements, Sprite-backed Images, colors, text, labeled and icon-only buttons, generic component entries, same-object component references, typed serialized field values, and optional `buildGroup` review labels. In the Document Builder, related objects such as the navigation controls can be selected as a named group; their custom components appear as readable child changes. `buildGroup` is Editor-only organization metadata and does not create a scene object. Unlabeled objects remain selectable change by change.

`UIWDemoActionButton.cs` is a separate example runtime script. It demonstrates configuring a compiled `MonoBehaviour` through the generic component list; it is not part of the document parser or builder implementation.

`Image` elements require a Sprite asset reference in `spritePath`; the example uses a 1×1 white Sprite tinted with the element color as a scalable flat graphic. Button text is optional, so image-only controls are allowed. Themes, image slicing options, layout groups, and document-defined animations are not part of this schema yet.

This document uses `schemaVersion: 3` for generic component entries. Schema versions 1 and 2 remain supported, including their legacy `scripts` list and Image convenience type.
