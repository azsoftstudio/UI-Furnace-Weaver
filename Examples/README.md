# UIWeaver Examples

## Document Builder

Open **Tools → UI Weaver → Document Builder**, choose a UIW JSON document, and click **Analyze**. Analysis is read-only and shows diagnostics, a hierarchy preview, and proposed scene changes. Review the changes, select the groups or individual items to apply, then click **Build Selected**. The build uses Unity Undo; it does not save the Scene automatically. Use the error copy actions to share diagnostics with an AI assistant.

The builder currently applies schema versions 1–3. Schema 4 can be parsed, serialized, and structurally checked by the runtime, but it is not yet supported by the review planner or Scene builder. `Schema4Draft.json` is therefore a format-design example and cannot currently be built.

## Nebula Command Dashboard

1. Let Unity import `ComplexDashboard.json` and the scripts in `Examples/Runtime`.
2. Open **Tools → UI Weaver → Document Builder**, select `ComplexDashboard.json`, and click **Analyze**.
3. Review the proposed groups and individual component changes, then select the changes you want and click **Build Selected**.

The document describes a dark command dashboard with a header, navigation, mission card, fleet readiness cards, objectives, and footer. It exercises stable IDs, nested parent/child elements, Sprite-backed Images, colors, text, labeled and icon-only buttons, generic component entries, same-object component references, typed serialized field values, and optional `buildGroup` review labels. In the Document Builder, related objects such as the navigation controls can be selected as a named group; their custom components appear as readable child changes. `buildGroup` is Editor-only organization metadata and does not create a scene object. Unlabeled objects remain selectable change by change.

`UIWDemoActionButton.cs` is a separate example runtime script. It demonstrates configuring a compiled `MonoBehaviour` through the generic component list; it is not part of the document parser or builder implementation.

`Image` elements require a Sprite asset reference in `spritePath`; the example uses a 1×1 white Sprite tinted with the element color as a scalable flat graphic. Button text is optional, so image-only controls are allowed. This schema-3 example does not demonstrate full RectTransform, CanvasScaler, multi-Canvas, layout-group, or document-defined animation support.

This document uses `schemaVersion: 3` for generic component entries. Schema versions 1 and 2 remain supported, including their legacy `scripts` list and Image convenience type.
