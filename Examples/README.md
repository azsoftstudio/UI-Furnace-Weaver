# UIWeaver Examples

## Included documents

| Document | Schema | Status |
| --- | --- | --- |
| [`ComplexDashboard.json`](ComplexDashboard.json) | 3 | Main walkthrough; includes a Sprite and demo component. |
| [`MainMenu.json`](MainMenu.json) | 1 | Small legacy-format example. |
| [`MainMenuFixedSpacing.json`](MainMenuFixedSpacing.json) | 1 | Main menu layout example. |
| [`TypographyStudio.json`](TypographyStudio.json) | 3 | Typography and paragraph layout example. |
| [`Schema4Draft.json`](Schema4Draft.json) | 4 | Initial generic translator example: multiple Canvas settings, RectTransforms, and generic Components. |
| [`Schema4MissionControl.json`](Schema4MissionControl.json) | 4 | Complex responsive mission-control UI exercising schema 4 objects, generic uGUI Components, references, layout, and events. |

The builder accepts schemas 1–4. Schema 4 supports a broader generic model but still has the limitations listed in the document-format guide. Review each example in the Editor before using it as a starting point for a project.

## Document Builder

Open **Tools → UI Weaver → Document Builder**, choose a UIW JSON document, and click **Proceed to Review**. Analysis is read-only and shows diagnostics, a hierarchy preview, and proposed scene changes. Review the changes, select the groups or individual items to apply, then click **Build selected changes**. The build uses Unity Undo; it does not save the Scene automatically. Use the copy actions to share diagnostic details with a developer or support contact.

The builder currently applies schema versions 1–4. `Schema4Draft.json` can be reviewed and built using the initial generic translator. It is still named “Draft” as a schema exploration example and does not demonstrate automatic migration, every serialized Unity type, or all layout components.

## Schema 4 Mission Control

`Schema4MissionControl.json` is the larger end-to-end scenario. Select it in **Tools → UI Weaver → Document Builder**, choose **Proceed to Review**, review the complete hierarchy and operation groups, then choose **Build selected changes**. The document contains 112 GameObjects, 132 Components, and 11 persistent UnityEvent bindings. Its content revision is `1.0.1`.

It exercises three root Canvases (static backdrop, interactive interface, and transient notifications), a nested modal Canvas with sorting override, 1920 × 1080 `CanvasScaler` reference-resolution scaling, stretched and offset RectTransforms, UGUI Images and Text, a Sprite GUID/local-file-ID reference, Buttons, Toggle, Slider, `HorizontalLayoutGroup`, `VerticalLayoutGroup`, `LayoutElement`, `ContentSizeFitter`, masked ScrollRects, CanvasGroup, `$object`/`$component`/`$transform` references, an optional Scene reference, build groups, and the external `UIWDemoMissionController` script. The script switches pages, changes density and accent, opens/closes the deployment dialog, and shows/dismisses a notification. Deployment stays in simulation mode and does not load a Scene.

To try device layouts, enter Play Mode and resize the Game view across wide, square, and portrait aspect ratios. The Canvases scale from their reference resolution while stretched anchors and layout groups adapt their children. UIWeaver does not create an EventSystem or select an input module; interactive controls need an EventSystem and an input module compatible with the project. The optional `projectEventSystem` Scene reference can be assigned during review. Rebuild and Undo are useful checks because this file also exercises updates and typed references. The UI has not been visually checked at all target sizes by the package author; use it as a stress-test and report clipping, layout, validation, or interaction issues.

The document is intentionally dense rather than a production design system. It demonstrates the current schema 4 surface; automatic schema migration, arbitrary custom serialization, all Unity serialized-property kinds, and every third-party prefab workflow are not implied.

## Nebula Command Dashboard

1. Let Unity import `ComplexDashboard.json` and the scripts in `Examples/Runtime`.
2. Open **Tools → UI Weaver → Document Builder**, select `ComplexDashboard.json`, and click **Proceed to Review**.
3. Review the proposed groups and individual component changes, then select the changes you want and click **Build selected changes**.

The document describes a dark command dashboard with a header, navigation, mission card, fleet readiness cards, objectives, and footer. It exercises stable IDs, nested parent/child elements, Sprite-backed Images, colors, text, labeled and icon-only buttons, generic component entries, same-object component references, typed serialized field values, and optional `buildGroup` review labels. In the Document Builder, related objects such as the navigation controls can be selected as a named group; their custom components appear as readable child changes. `buildGroup` is Editor-only organization metadata and does not create a scene object. Unlabeled objects remain selectable change by change.

`UIWDemoActionButton.cs` is a separate example runtime script. It demonstrates configuring a compiled `MonoBehaviour` through the generic component list; it is not part of the document parser or builder implementation.

`Image` elements require a Sprite asset reference in `spritePath`; the example uses a 1×1 white Sprite tinted with the element color as a scalable flat graphic. Button text is optional, so image-only controls are allowed. This schema-3 example does not demonstrate full RectTransform, CanvasScaler, multi-Canvas, layout-group, or document-defined animation support.

The dashboard uses `schemaVersion: 3` for generic component entries. Schema versions 1 and 2 remain supported, including their legacy `scripts` list and Image convenience type.
