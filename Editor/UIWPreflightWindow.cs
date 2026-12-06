using System;
using System.Collections.Generic;
using System.IO;
using AZSoftStudio.UIWeaver;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal sealed class UIWPreflightWindow : EditorWindow
    {
        private sealed class UIWHierarchyEntry
        {
            public string Id;
            public int TreeId;
            public string DisplayName;
            public List<UIWHierarchyEntry> Children = new List<UIWHierarchyEntry>();
        }

        private sealed class UIWPlanRow
        {
            public bool IsGroup;
            public bool IsExpanded;
            public string GroupKey;
            public string Title;
            public string Summary;
            public int Depth;
            public UIWPlannedOperation Operation;
        }

        private sealed class UIWDocumentPickerEntry
        {
            public TextAsset Asset;
            public string AssetPath;
        }

        private sealed class UIWDocumentPickerPopup : PopupWindowContent
        {
            private readonly Action<TextAsset> onSelected;
            private readonly List<UIWDocumentPickerEntry> allDocuments = new List<UIWDocumentPickerEntry>();
            private readonly List<UIWDocumentPickerEntry> visibleDocuments = new List<UIWDocumentPickerEntry>();
            private ListView documentList;
            private Label emptyMessage;

            public UIWDocumentPickerPopup(Action<TextAsset> onSelected)
            {
                this.onSelected = onSelected;
                string[] guids = AssetDatabase.FindAssets("t:TextAsset");
                for (int i = 0; i < guids.Length; i++)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!string.Equals(Path.GetExtension(assetPath), ".json", StringComparison.OrdinalIgnoreCase)) continue;
                    TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
                    if (!IsUIWDocumentAsset(asset)) continue;
                    allDocuments.Add(new UIWDocumentPickerEntry { Asset = asset, AssetPath = assetPath });
                }
                allDocuments.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.AssetPath, right.AssetPath));
            }

            public override Vector2 GetWindowSize()
            {
                return new Vector2(400, 380);
            }

            public override VisualElement CreateGUI()
            {
                var root = new VisualElement();
                root.style.flexDirection = FlexDirection.Column;
                root.style.minWidth = 0;
                root.style.minHeight = 0;
                root.style.paddingLeft = 6;
                root.style.paddingRight = 6;
                root.style.paddingTop = 6;
                root.style.paddingBottom = 6;

                var heading = new Label("UIWeaver JSON documents");
                heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                root.Add(heading);

                var search = new ToolbarSearchField();
                search.style.marginTop = 4;
                search.RegisterValueChangedCallback(evt => Refresh(evt.newValue));
                root.Add(search);

                documentList = new ListView(visibleDocuments, 40, MakeDocumentRow, BindDocumentRow)
                {
                    selectionType = SelectionType.Single,
                    horizontalScrollingEnabled = false,
                    virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
                };
                documentList.style.flexGrow = 1;
                documentList.style.flexShrink = 1;
                documentList.style.minWidth = 0;
                documentList.style.minHeight = 0;
                documentList.selectionChanged += SelectDocument;
                root.Add(documentList);

                emptyMessage = new Label();
                emptyMessage.style.whiteSpace = WhiteSpace.Normal;
                emptyMessage.style.marginTop = 8;
                emptyMessage.style.flexGrow = 1;
                root.Add(emptyMessage);
                Refresh(string.Empty);
                return root;
            }

            private static VisualElement MakeDocumentRow()
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Column;
                row.style.justifyContent = Justify.Center;
                row.style.minWidth = 0;

                var name = new Label { name = "document-name" };
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.textOverflow = TextOverflow.Ellipsis;
                row.Add(name);

                var path = new Label { name = "document-path" };
                path.style.fontSize = 10;
                path.style.opacity = 0.72f;
                path.style.whiteSpace = WhiteSpace.NoWrap;
                path.style.textOverflow = TextOverflow.Ellipsis;
                row.Add(path);
                return row;
            }

            private void BindDocumentRow(VisualElement row, int index)
            {
                UIWDocumentPickerEntry entry = visibleDocuments[index];
                Label name = row.Q<Label>("document-name");
                Label path = row.Q<Label>("document-path");
                name.text = Path.GetFileName(entry.AssetPath);
                name.tooltip = entry.AssetPath;
                path.text = entry.AssetPath;
                path.tooltip = entry.AssetPath;
            }

            private void Refresh(string query)
            {
                visibleDocuments.Clear();
                string filter = query ?? string.Empty;
                for (int i = 0; i < allDocuments.Count; i++)
                {
                    UIWDocumentPickerEntry entry = allDocuments[i];
                    if (!string.IsNullOrWhiteSpace(filter) &&
                        entry.AssetPath.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    visibleDocuments.Add(entry);
                }

                if (documentList != null) documentList.Rebuild();
                if (emptyMessage != null)
                {
                    emptyMessage.text = allDocuments.Count == 0
                        ? "No UIWeaver JSON documents were found in the project. Import a .json document with format \"uiw\" to use it here."
                        : "No documents match this search.";
                    emptyMessage.style.display = visibleDocuments.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (documentList != null)
                    documentList.style.display = visibleDocuments.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }

            private void SelectDocument(IEnumerable<object> selectedItems)
            {
                foreach (object item in selectedItems)
                {
                    UIWDocumentPickerEntry entry = item as UIWDocumentPickerEntry;
                    if (entry == null) continue;
                    onSelected?.Invoke(entry.Asset);
                    if (editorWindow != null) editorWindow.Close();
                    return;
                }
            }
        }

        private TextAsset source;
        private UIWPreflightResult result;
        private ScrollView mainContentScroll;
        private UnityEngine.UIElements.Button documentPickerButton;
        private Label documentPickerName;
        private UnityEngine.UIElements.Button reviewButton;
        private Foldout diagnosticsFoldout;
        private Foldout hierarchyFoldout;
        private Foldout operationsFoldout;
        private VisualElement diagnosticDetail;
        private VisualElement operationDetail;
        private ListView diagnosticList;
        private TreeView hierarchyList;
        private ListView operationList;
        private ToolbarSearchField operationSearchField;
        private Toggle selectAllToggle;
        private List<UIWHierarchyEntry> hierarchyEntries;
        private Texture hierarchyGameObjectIcon;
        private VisualElement resultSummary;
        private Label workflowStatus;
        private HelpBox buildActionHelp;
        private ToolbarButton copyAllErrorsButton;
        private Label readOnlyNote;
        private Label selectionSummary;
        private HelpBox selectionDependencyHelp;
        private UnityEngine.UIElements.Button buildSelectedButton;
        private bool diagnosticsBuilt;
        private bool hierarchyBuilt;
        private bool operationsBuilt;
        private UIWPreflightDiagnostic selectedDiagnostic;
        private UIWPlannedOperation selectedOperation;
        private List<UIWPlanRow> operationRows = new List<UIWPlanRow>();
        private readonly Dictionary<string, List<UIWPlannedOperation>> operationsByGroup = new Dictionary<string, List<UIWPlannedOperation>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, UIWPlannedOperation> operationsById = new Dictionary<string, UIWPlannedOperation>(StringComparer.Ordinal);
        private readonly Dictionary<string, UIWElement> documentElementsById = new Dictionary<string, UIWElement>(StringComparer.Ordinal);
        private UIWDocument indexedDocument;
        private readonly HashSet<string> expandedGroupKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Foldout technicalDetailsFoldout;
        private List<UIWScriptField> selectedDetailFields;
        private readonly HashSet<string> selectedOperationIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> knownOperationIds = new HashSet<string>(StringComparer.Ordinal);
        private string operationSearchQuery = string.Empty;
        private string analyzedDocumentText;
        private string analyzedScenePath;
        private int analyzedSceneHandle;

        public void SetDocument(TextAsset document)
        {
            SetSelectedDocument(document);
        }

        private void SetSelectedDocument(TextAsset document)
        {
            source = IsUIWDocumentAsset(document) ? document : null;
            result = null;
            selectedDiagnostic = null;
            selectedOperation = null;
            selectedOperationIds.Clear();
            knownOperationIds.Clear();
            expandedGroupKeys.Clear();
            operationSearchQuery = string.Empty;
            UpdateDocumentPickerButton();
            if (rootVisualElement != null) RebuildReport();
        }

        private void OpenDocumentPicker()
        {
            if (documentPickerButton == null) return;
            UnityEditor.PopupWindow.Show(documentPickerButton.worldBound, new UIWDocumentPickerPopup(SetSelectedDocument));
        }

        private void UpdateDocumentPickerButton()
        {
            if (documentPickerButton == null) return;
            string assetPath = source == null ? string.Empty : AssetDatabase.GetAssetPath(source);
            string displayName = string.IsNullOrEmpty(assetPath)
                ? "Select a UIWeaver JSON document…"
                : Path.GetFileName(assetPath);
            if (documentPickerName != null) documentPickerName.text = displayName;
            else documentPickerButton.text = displayName;
            documentPickerButton.tooltip = string.IsNullOrEmpty(assetPath)
                ? "Choose an imported JSON asset whose format is \"uiw\"."
                : assetPath;
        }

        private static bool IsUIWDocumentAsset(TextAsset asset)
        {
            if (asset == null) return false;
            string assetPath = AssetDatabase.GetAssetPath(asset);
            return string.Equals(Path.GetExtension(assetPath), ".json", StringComparison.OrdinalIgnoreCase) &&
                   HasUIWFormatMarker(asset.text);
        }

        private static bool HasUIWFormatMarker(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            int key = json.IndexOf("\"format\"", StringComparison.Ordinal);
            if (key < 0) return false;
            int colon = json.IndexOf(':', key + 8);
            if (colon < 0) return false;
            int value = colon + 1;
            while (value < json.Length && char.IsWhiteSpace(json[value])) value++;
            return value + 4 < json.Length && json[value] == '"' &&
                   string.CompareOrdinal(json, value + 1, "uiw", 0, 3) == 0 && json[value + 4] == '"';
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.style.flexDirection = FlexDirection.Column;
            rootVisualElement.style.minHeight = 0;
            rootVisualElement.style.minWidth = 0;
            rootVisualElement.style.paddingLeft = 8;
            rootVisualElement.style.paddingRight = 8;
            rootVisualElement.style.paddingTop = 6;
            rootVisualElement.style.paddingBottom = 6;

            var toolbar = new Toolbar();
            var windowTitle = new Label("UI Weaver") { name = "window-title" };
            windowTitle.style.fontSize = 15;
            windowTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            toolbar.Add(windowTitle);
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            toolbar.Add(spacer);
            rootVisualElement.Add(toolbar);

            // Keep the workflow header and review sections inside one bounded scroll area.
            // Without this, an expanded detail panel can push later categories past the window edge.
            mainContentScroll = new ScrollView(ScrollViewMode.Vertical);
            mainContentScroll.style.flexGrow = 1;
            mainContentScroll.style.flexShrink = 1;
            mainContentScroll.style.minHeight = 0;
            mainContentScroll.style.minWidth = 0;
            mainContentScroll.style.width = Length.Percent(100);
            mainContentScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            mainContentScroll.contentContainer.style.minWidth = 0;
            mainContentScroll.contentContainer.style.width = Length.Percent(100);
            rootVisualElement.Add(mainContentScroll);

            var subtitle = new Label("Build a Unity UI from a JSON document.");
            subtitle.style.opacity = 0.78f;
            subtitle.style.marginTop = 2;
            mainContentScroll.Add(subtitle);

            var sourceRow = new VisualElement();
            sourceRow.style.flexDirection = FlexDirection.Row;
            sourceRow.style.alignItems = Align.Center;
            sourceRow.style.marginTop = 6;
            sourceRow.style.marginBottom = 6;
            var pickerLabel = new Label("UI document");
            pickerLabel.style.minWidth = 78;
            pickerLabel.style.marginRight = 4;
            sourceRow.Add(pickerLabel);

            documentPickerButton = new UnityEngine.UIElements.Button(OpenDocumentPicker);
            documentPickerButton.style.flexGrow = 1;
            documentPickerButton.style.flexShrink = 1;
            documentPickerButton.style.minWidth = 0;
            documentPickerButton.style.height = 22;
            documentPickerButton.style.paddingLeft = 6;
            documentPickerButton.style.paddingRight = 6;
            var pickerContents = new VisualElement();
            pickerContents.style.flexDirection = FlexDirection.Row;
            pickerContents.style.alignItems = Align.Center;
            pickerContents.style.minWidth = 0;
            pickerContents.style.flexGrow = 1;
            pickerContents.style.width = Length.Percent(100);
            pickerContents.style.alignSelf = Align.Stretch;
            documentPickerName = new Label();
            documentPickerName.style.flexGrow = 1;
            documentPickerName.style.flexShrink = 1;
            documentPickerName.style.minWidth = 0;
            documentPickerName.style.whiteSpace = WhiteSpace.NoWrap;
            documentPickerName.style.textOverflow = TextOverflow.Ellipsis;
            pickerContents.Add(documentPickerName);
            var pickerArrow = new Label("▾");
            pickerArrow.style.marginLeft = 8;
            pickerArrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            pickerArrow.pickingMode = PickingMode.Ignore;
            pickerContents.Add(pickerArrow);
            documentPickerButton.Add(pickerContents);
            sourceRow.Add(documentPickerButton);
            UpdateDocumentPickerButton();

            reviewButton = new UnityEngine.UIElements.Button(Analyze) { text = "Proceed to Review" };
            reviewButton.style.marginLeft = 4;
            reviewButton.SetEnabled(source != null);
            sourceRow.Add(reviewButton);
            mainContentScroll.Add(sourceRow);

            resultSummary = new VisualElement();
            resultSummary.style.marginBottom = 4;
            mainContentScroll.Add(resultSummary);

            workflowStatus = new Label();
            workflowStatus.style.unityFontStyleAndWeight = FontStyle.Bold;
            workflowStatus.style.marginTop = 4;
            workflowStatus.style.marginBottom = 4;
            mainContentScroll.Add(workflowStatus);

            readOnlyNote = new Label();
            readOnlyNote.style.fontSize = 12;
            readOnlyNote.style.opacity = 0.72f;
            readOnlyNote.style.marginBottom = 10;
            mainContentScroll.Add(readOnlyNote);

            copyAllErrorsButton = new ToolbarButton(CopyAllErrors) { text = "Copy all errors" };
            copyAllErrorsButton.SetEnabled(false);
            copyAllErrorsButton.style.display = DisplayStyle.None;

            diagnosticsFoldout = new Foldout { text = "Issues and checks", value = false };
            diagnosticsFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureDiagnosticList();
            });
            diagnosticsFoldout.Add(copyAllErrorsButton);
            mainContentScroll.Add(diagnosticsFoldout);

            operationsFoldout = new Foldout { text = "Scene changes", value = false };
            operationsFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureOperationList();
            });
            mainContentScroll.Add(operationsFoldout);

            buildSelectedButton = new UnityEngine.UIElements.Button { text = "Build selected changes" };
            buildSelectedButton.SetEnabled(false);
            buildSelectedButton.clicked += BuildSelected;
            buildSelectedButton.style.marginTop = 8;
            buildSelectedButton.style.display = DisplayStyle.None;
            var buildFooter = new VisualElement();
            buildFooter.style.flexDirection = FlexDirection.Column;
            buildFooter.style.flexShrink = 0;
            buildFooter.style.minWidth = 0;
            rootVisualElement.Add(buildFooter);
            buildFooter.Add(buildSelectedButton);
            buildActionHelp = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            buildActionHelp.style.display = DisplayStyle.None;
            buildFooter.Add(buildActionHelp);

            hierarchyFoldout = new Foldout { text = "UI hierarchy", value = false };
            hierarchyFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureHierarchyList();
            });
            mainContentScroll.Add(hierarchyFoldout);

            RebuildReport();
        }

        private void Analyze()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                result = UIWPreflight.Analyze(source, scene);
                analyzedDocumentText = source == null ? null : source.text;
                analyzedScenePath = scene.path;
                analyzedSceneHandle = scene.handle;
            }
            catch (Exception exception)
            {
                result = new UIWPreflightResult();
                analyzedDocumentText = source == null ? null : source.text;
                analyzedScenePath = SceneManager.GetActiveScene().path;
                analyzedSceneHandle = SceneManager.GetActiveScene().handle;
                result.Diagnostics.Add(new UIWPreflightDiagnostic
                {
                    Severity = UIWDiagnosticSeverity.Error,
                    Code = "UIW9000",
                    Location = "analysis",
                    Message = "Analysis stopped due to an Editor error: " + exception.GetType().Name + ": " + exception.Message
                });
            }
            selectedDiagnostic = null;
            selectedOperation = null;
            selectedOperationIds.Clear();
            knownOperationIds.Clear();
            expandedGroupKeys.Clear();
            operationSearchQuery = string.Empty;
            if (result != null)
            {
                bool canSelectWholePlan = !result.HasErrors;
                for (int i = 0; i < result.Operations.Count; i++)
                {
                    knownOperationIds.Add(result.Operations[i].Id);
                    if (canSelectWholePlan) selectedOperationIds.Add(result.Operations[i].Id);
                }
            }
            diagnosticList = null;
            operationList = null;
            diagnosticsBuilt = false;
            operationsBuilt = false;
            RebuildReport();
        }

        private void RebuildReport()
        {
            if (resultSummary == null) return;
            if (readOnlyNote != null)
                readOnlyNote.text = "Target scene: " + SceneManager.GetActiveScene().name + ". Analyzing does not change this scene.";
            if (result == null)
            {
                if (workflowStatus != null) workflowStatus.text = source == null
                    ? "Choose a UI document to continue."
                    : "Select Proceed to Review to check this document against the active scene.";
                if (reviewButton != null)
                {
                    reviewButton.text = "Proceed to Review";
                    reviewButton.SetEnabled(source != null);
                }
                if (buildSelectedButton != null) buildSelectedButton.style.display = DisplayStyle.None;
                if (buildActionHelp != null) buildActionHelp.style.display = DisplayStyle.None;
                diagnosticsFoldout.style.display = DisplayStyle.None;
                hierarchyFoldout.style.display = DisplayStyle.None;
                operationsFoldout.style.display = DisplayStyle.None;
                resultSummary.Clear();
                AddStatusPanel(source == null ? "CHOOSE A UI FILE" : "READY FOR REVIEW",
                    source == null ? "Select a JSON UI document above to begin." : source.name,
                    null, StatusTone.Neutral);
                if (readOnlyNote != null) readOnlyNote.text = "Analysis checks the document and open scene. It does not change the scene.";
                copyAllErrorsButton?.SetEnabled(false);
                if (copyAllErrorsButton != null)
                {
                    copyAllErrorsButton.text = "Copy all errors";
                    copyAllErrorsButton.style.display = DisplayStyle.None;
                }
                diagnosticsFoldout.text = "Issues and checks";
                hierarchyFoldout.text = "UI hierarchy";
                operationsFoldout.text = "Scene changes";
                diagnosticsFoldout.contentContainer.Clear();
                diagnosticsFoldout.Add(copyAllErrorsButton);
                hierarchyFoldout.contentContainer.Clear();
                operationsFoldout.contentContainer.Clear();
                diagnosticsFoldout.value = false;
                hierarchyFoldout.value = false;
                operationsFoldout.value = false;
                diagnosticList = null;
                hierarchyList = null;
                hierarchyEntries = null;
                operationList = null;
                diagnosticsBuilt = false;
                hierarchyBuilt = false;
                operationsBuilt = false;
                return;
            }

            int errors = CountDiagnostics(UIWDiagnosticSeverity.Error);
            int warnings = CountDiagnostics(UIWDiagnosticSeverity.Warning);
            int infos = CountDiagnostics(UIWDiagnosticSeverity.Info);
            if (reviewButton != null)
            {
                reviewButton.text = "Re-analyze";
                reviewButton.SetEnabled(source != null);
            }
            string state = result.HasErrors ? "FIX ISSUES FIRST" : "READY TO BUILD";
            if (workflowStatus != null)
                workflowStatus.text = result.HasErrors
                    ? "Fix the issues listed below before building. Select an issue to read how to resolve it."
                    : "Review the changes below. Clear any changes you do not want added to the open scene.";
            if (buildSelectedButton != null) buildSelectedButton.style.display = DisplayStyle.Flex;
            hierarchyFoldout.style.display = DisplayStyle.Flex;
            operationsFoldout.style.display = DisplayStyle.Flex;
            if (buildActionHelp != null)
            {
                buildActionHelp.text = result.HasErrors
                    ? "The UI cannot be built while errors remain. Select an issue above for its details."
                    : result.Operations.Count == 0
                        ? "No scene changes are needed for this document."
                        : "Only checked changes are added or updated. The scene is not saved automatically; use Unity Undo to reverse the build.";
                buildActionHelp.style.display = DisplayStyle.Flex;
            }
            string documentLabel = source == null ? "(no document)" : source.name;
            resultSummary.Clear();
            string[] counts =
            {
                errors + " errors",
                warnings + " warnings",
                infos + " notes",
                result.Operations.Count + " changes"
            };
            AddStatusPanel(state, documentLabel, counts,
                result.HasErrors ? StatusTone.Error : StatusTone.Success);
            copyAllErrorsButton?.SetEnabled(errors > 0);
            if (copyAllErrorsButton != null)
            {
                copyAllErrorsButton.text = "Copy all errors";
                copyAllErrorsButton.style.display = errors > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            diagnosticsFoldout.text = result.HasErrors ? "Issues to fix (" + errors + ")" : "Warnings and notes (" + (warnings + infos) + ")";
            diagnosticsFoldout.style.display = result.Diagnostics.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            int elementCount = result.Document == null || result.Document.elements == null ? 0 : result.Document.elements.Count;
            int hierarchyCount = elementCount + (result.Document != null && result.Document.canvas != null ? 1 : 0);
            hierarchyFoldout.text = "UI hierarchy (" + hierarchyCount + " objects)";
            operationsFoldout.text = "Changes to apply to the scene (" + result.Operations.Count + ")";
            diagnosticsFoldout.contentContainer.Clear();
            diagnosticsFoldout.Add(copyAllErrorsButton);
            hierarchyFoldout.contentContainer.Clear();
            operationsFoldout.contentContainer.Clear();
            diagnosticList = null;
            hierarchyList = null;
            hierarchyEntries = null;
            operationList = null;
            diagnosticsBuilt = false;
            hierarchyBuilt = false;
            operationsBuilt = false;
            hierarchyFoldout.value = false;
            // The user has reached the review step; expose the selection controls immediately.
            // The ListView is virtualized and groups remain collapsed, so this stays bounded for large plans.
            operationsFoldout.value = true;
            EnsureOperationList();
            diagnosticsFoldout.value = errors > 0;
            if (diagnosticsFoldout.value) EnsureDiagnosticList();
        }

        private void EnsureDiagnosticList()
        {
            if (diagnosticsBuilt || result == null) return;
            diagnosticsBuilt = true;
            if (result.Diagnostics.Count == 0)
            {
                diagnosticsFoldout.Add(new Label("No diagnostics to show."));
                return;
            }
            diagnosticDetail = new VisualElement();
            diagnosticList = new ListView(result.Diagnostics, 36, MakeDiagnosticRow, BindDiagnosticRow)
            {
                selectionType = SelectionType.Single,
                horizontalScrollingEnabled = false,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
            };
            diagnosticList.style.height = Math.Min(300, Math.Max(72, result.Diagnostics.Count * 36));
            diagnosticList.selectionChanged += selected =>
            {
                selectedDiagnostic = null;
                foreach (object item in selected)
                {
                    selectedDiagnostic = item as UIWPreflightDiagnostic;
                    break;
                }
                RenderDiagnosticDetail();
            };
            diagnosticsFoldout.Add(diagnosticList);
            diagnosticsFoldout.Add(diagnosticDetail);
            RenderDiagnosticDetail();
        }

        private VisualElement MakeDiagnosticRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 34;
            var summary = new Label { name = "summary" };
            summary.style.flexGrow = 1;
            summary.style.minWidth = 0;
            summary.style.whiteSpace = WhiteSpace.NoWrap;
            summary.style.textOverflow = TextOverflow.Ellipsis;
            summary.style.fontSize = 12;
            row.Add(summary);
            var copy = new ToolbarButton { name = "copy", text = "Copy details" };
            copy.clicked += () =>
            {
                UIWPreflightDiagnostic diagnostic = row.userData as UIWPreflightDiagnostic;
                if (diagnostic == null) return;
                CopyDiagnostic(diagnostic);
                copy.text = "Copied";
            };
            row.Add(copy);
            return row;
        }

        private void BindDiagnosticRow(VisualElement row, int index)
        {
            UIWPreflightDiagnostic diagnostic = result.Diagnostics[index];
            row.userData = diagnostic;
            Label summary = row.Q<Label>("summary");
            summary.text = diagnostic.Severity.ToString() + ": " + diagnostic.Message;
            summary.tooltip = diagnostic.Message;
            ToolbarButton copy = row.Q<ToolbarButton>("copy");
            copy.SetEnabled(true);
            copy.text = "Copy details";
            copy.tooltip = "Copy this message with its Unity location and code.";
        }

        private void RenderDiagnosticDetail()
        {
            if (diagnosticDetail == null) return;
            diagnosticDetail.Clear();
            if (selectedDiagnostic == null) return;
            var detail = new HelpBox(selectedDiagnostic.Message, ToHelpBoxType(selectedDiagnostic.Severity));
            diagnosticDetail.Add(detail);
            var location = new Label("Where: " + selectedDiagnostic.Location);
            location.style.whiteSpace = WhiteSpace.Normal;
            location.style.marginTop = 4;
            diagnosticDetail.Add(location);
            var technical = new Foldout { text = "Unity diagnostic code", value = false };
            technical.Add(new Label(selectedDiagnostic.Code));
            diagnosticDetail.Add(technical);
        }

        private void EnsureHierarchyList()
        {
            if (hierarchyBuilt || hierarchyFoldout == null) return;
            hierarchyBuilt = true;
            if (result == null || result.Document == null || result.Document.elements == null)
            {
                hierarchyFoldout.Add(new Label("Fix the document issues above to view its UI hierarchy."));
                return;
            }

            UIWDocument document = result.Document;
            var childrenByParent = new Dictionary<string, List<UIWHierarchyEntry>>(StringComparer.Ordinal);
            hierarchyEntries = new List<UIWHierarchyEntry>(document.elements.Count + 1);
            var canvasEntry = new UIWHierarchyEntry
            {
                Id = document.canvas.id,
                TreeId = 1,
                DisplayName = "UIW_Canvas"
            };
            hierarchyEntries.Add(canvasEntry);

            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                if (element == null) continue;
                string parentId = string.IsNullOrEmpty(element.parentId) ? document.canvas.id : element.parentId;
                var entry = new UIWHierarchyEntry
                {
                    Id = element.id,
                    TreeId = hierarchyEntries.Count + 1,
                    DisplayName = string.IsNullOrWhiteSpace(element.name) ? element.type : element.name
                };
                hierarchyEntries.Add(entry);
                List<UIWHierarchyEntry> children;
                if (!childrenByParent.TryGetValue(parentId, out children))
                {
                    children = new List<UIWHierarchyEntry>();
                    childrenByParent.Add(parentId, children);
                }
                children.Add(entry);
            }

            var traversal = new Stack<UIWHierarchyEntry>();
            var postOrder = new Stack<UIWHierarchyEntry>();
            traversal.Push(canvasEntry);
            while (traversal.Count > 0)
            {
                UIWHierarchyEntry current = traversal.Pop();
                postOrder.Push(current);
                List<UIWHierarchyEntry> children;
                if (!childrenByParent.TryGetValue(current.Id, out children)) continue;
                current.Children = children;
                for (int i = children.Count - 1; i >= 0; i--)
                    traversal.Push(children[i]);
            }

            var treeItemsById = new Dictionary<int, TreeViewItemData<UIWHierarchyEntry>>(hierarchyEntries.Count);
            while (postOrder.Count > 0)
            {
                UIWHierarchyEntry entry = postOrder.Pop();
                var childItems = new List<TreeViewItemData<UIWHierarchyEntry>>(entry.Children.Count);
                for (int i = 0; i < entry.Children.Count; i++)
                {
                    TreeViewItemData<UIWHierarchyEntry> childItem;
                    if (treeItemsById.TryGetValue(entry.Children[i].TreeId, out childItem))
                        childItems.Add(childItem);
                }
                treeItemsById[entry.TreeId] = new TreeViewItemData<UIWHierarchyEntry>(entry.TreeId, entry, childItems);
            }

            TreeViewItemData<UIWHierarchyEntry> rootItem = treeItemsById[canvasEntry.TreeId];
            hierarchyList = new TreeView(24, MakeHierarchyRow, BindHierarchyRow)
            {
                selectionType = SelectionType.None,
                horizontalScrollingEnabled = false,
            };
            hierarchyList.style.minWidth = 0;
            hierarchyList.SetRootItems(new List<TreeViewItemData<UIWHierarchyEntry>> { rootItem });
            hierarchyList.ExpandAll();
            hierarchyList.style.height = Math.Min(320, Math.Max(48, hierarchyList.GetTreeCount() * 24));
            hierarchyFoldout.Add(hierarchyList);
        }

        private VisualElement MakeHierarchyRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minWidth = 0;
            row.style.height = 24;
            var icon = new Image { name = "hierarchy-icon" };
            icon.style.width = 16;
            icon.style.height = 16;
            icon.style.marginRight = 4;
            row.Add(icon);
            var label = new Label { name = "hierarchy-label" };
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.minWidth = 0;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.fontSize = 12;
            row.Add(label);
            return row;
        }

        private void BindHierarchyRow(VisualElement row, int index)
        {
            UIWHierarchyEntry entry = hierarchyList.GetItemDataForIndex<UIWHierarchyEntry>(index);
            Label label = row.Q<Label>("hierarchy-label");
            Image icon = row.Q<Image>("hierarchy-icon");
            if (hierarchyGameObjectIcon == null)
                hierarchyGameObjectIcon = EditorGUIUtility.ObjectContent(null, typeof(GameObject)).image;
            icon.image = hierarchyGameObjectIcon;
            label.text = entry == null ? string.Empty : entry.DisplayName;
        }

        private void EnsureOperationList()
        {
            if (operationsBuilt || result == null) return;
            operationsBuilt = true;
            if (result.Operations.Count == 0)
            {
                operationsFoldout.Add(new Label("This document matches the open scene. There is nothing to add or update."));
                return;
            }
            var selectionBar = new VisualElement();
            selectionBar.style.flexDirection = FlexDirection.Row;
            selectionBar.style.alignItems = Align.Center;
            selectionBar.style.marginBottom = 4;
            selectAllToggle = new Toggle("Select all changes");
            selectAllToggle.tooltip = "Include every listed change. Clear the toggle to remove all changes; a mixed mark means only some are selected.";
            selectAllToggle.SetEnabled(!result.HasErrors);
            selectAllToggle.RegisterValueChangedCallback(evt =>
            {
                SetAllOperationsSelected(evt.newValue);
            });
            selectionBar.Add(selectAllToggle);
            operationsFoldout.Add(selectionBar);

            var toolbar = new Toolbar();
            operationSearchField = new ToolbarSearchField();
            operationSearchField.style.flexGrow = 1;
            operationSearchField.RegisterValueChangedCallback(evt => RefilterOperations(evt.newValue));
            toolbar.Add(operationSearchField);
            operationsFoldout.Add(toolbar);

            BuildOperationRows(string.Empty);
            operationDetail = new VisualElement();
            operationList = new ListView(operationRows, 38, MakeOperationRow, BindOperationRow)
            {
                selectionType = SelectionType.Single,
                horizontalScrollingEnabled = false,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
            };
            operationList.style.height = Math.Min(240, Math.Max(76, operationRows.Count * 38));
            operationList.style.flexShrink = 0;
            operationList.selectionChanged += selected =>
            {
                selectedOperation = null;
                foreach (object item in selected)
                {
                    UIWPlanRow row = item as UIWPlanRow;
                    selectedOperation = row == null ? null : row.Operation;
                    break;
                }
                RenderOperationDetail();
            };
            operationsFoldout.Add(operationList);
                selectionSummary = new Label();
            selectionSummary.style.marginTop = 6;
            operationsFoldout.Add(selectionSummary);
            selectionDependencyHelp = new HelpBox(string.Empty, HelpBoxMessageType.Warning);
            selectionDependencyHelp.style.display = DisplayStyle.None;
            operationsFoldout.Add(selectionDependencyHelp);
            operationDetail.style.flexDirection = FlexDirection.Column;
            operationDetail.style.alignItems = Align.Stretch;
            operationDetail.style.alignSelf = Align.Stretch;
            operationDetail.style.flexGrow = 0;
            operationDetail.style.flexShrink = 1;
            operationDetail.style.flexBasis = StyleKeyword.Auto;
            operationDetail.style.height = StyleKeyword.Auto;
            operationDetail.style.minWidth = 0;
            operationDetail.style.width = Length.Percent(100);
            operationDetail.style.marginTop = 5;
            operationDetail.style.marginBottom = 4;
            operationDetail.style.paddingLeft = 8;
            operationDetail.style.paddingRight = 8;
            operationDetail.style.paddingTop = 7;
            operationDetail.style.paddingBottom = 7;
            operationDetail.style.borderTopWidth = 1;
            operationDetail.style.borderLeftWidth = 1;
            operationDetail.style.borderRightWidth = 1;
            operationDetail.style.borderBottomWidth = 1;
            operationDetail.style.borderTopColor = EditorGUIUtility.isProSkin
                ? new Color(0.28f, 0.28f, 0.28f)
                : new Color(0.72f, 0.72f, 0.72f);
            operationDetail.style.borderLeftColor = EditorGUIUtility.isProSkin
                ? new Color(0.34f, 0.34f, 0.34f)
                : new Color(0.66f, 0.66f, 0.66f);
            operationDetail.style.borderRightColor = operationDetail.style.borderLeftColor;
            operationDetail.style.borderBottomColor = operationDetail.style.borderLeftColor;
            operationDetail.style.backgroundColor = EditorGUIUtility.isProSkin
                ? new Color(0.18f, 0.18f, 0.18f)
                : new Color(0.94f, 0.94f, 0.94f);
            operationsFoldout.Add(operationDetail);
            RenderOperationDetail();
            UpdateSelectionReview();
        }

        private VisualElement MakeOperationRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minWidth = 0;
            row.style.width = Length.Percent(100);
            var expand = new Foldout { name = "expand", text = string.Empty };
            expand.style.width = 20;
            expand.style.minWidth = 20;
            expand.style.marginRight = 2;
            expand.RegisterValueChangedCallback(evt =>
            {
                UIWPlanRow entry = row.userData as UIWPlanRow;
                if (entry != null && entry.IsGroup && evt.newValue != entry.IsExpanded)
                    ToggleBuildGroupExpanded(entry.GroupKey);
            });
            row.Add(expand);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                UIWPlanRow entry = row.userData as UIWPlanRow;
                if (entry == null || !entry.IsGroup || IsInsideControl(evt.target as VisualElement, row)) return;
                ToggleBuildGroupExpanded(entry.GroupKey);
                evt.StopPropagation();
            });
            var toggle = new Toggle { name = "selected" };
            toggle.style.marginRight = 3;
            toggle.RegisterValueChangedCallback(evt =>
            {
                UIWPlanRow entry = row.userData as UIWPlanRow;
                if (entry == null) return;
                if (entry.IsGroup) SetBuildGroupSelected(entry.GroupKey, evt.newValue);
                else if (entry.Operation != null)
                {
                    SetOperationSelected(entry.Operation, evt.newValue);
                }
                operationList?.Rebuild();
                UpdateSelectionReview();
            });
            row.Add(toggle);
            var content = new VisualElement();
            content.style.flexDirection = FlexDirection.Column;
            content.style.flexGrow = 1;
            content.style.flexShrink = 1;
            content.style.minWidth = 0;
            content.style.width = Length.Percent(100);
            content.style.paddingLeft = 4;
            var label = new Label { name = "label" };
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.fontSize = 12;
            content.Add(label);
            var summary = new Label { name = "summary" };
            summary.style.whiteSpace = WhiteSpace.NoWrap;
            summary.style.textOverflow = TextOverflow.Ellipsis;
            summary.style.fontSize = 10;
            summary.style.opacity = 0.78f;
            content.Add(summary);
            row.Add(content);
            return row;
        }

        private void BindOperationRow(VisualElement row, int index)
        {
            UIWPlanRow entry = operationRows[index];
            row.userData = entry;
            row.RemoveFromClassList("unity-toolbar");
            row.RemoveFromClassList("uiw-plan-child");
            Foldout expand = row.Q<Foldout>("expand");
            expand.SetEnabled(entry.IsGroup);
            expand.style.opacity = entry.IsGroup ? 1f : 0f;
            expand.style.height = 20;
            expand.SetValueWithoutNotify(entry.IsGroup && entry.IsExpanded);
            expand.tooltip = !entry.IsGroup ? string.Empty : entry.IsExpanded
                ? "Collapse this group and hide its changes."
                : "Expand this group to see its changes.";
            Toggle toggle = row.Q<Toggle>("selected");
            toggle.style.marginLeft = 0;
            if (entry.IsGroup)
            {
                row.AddToClassList("unity-toolbar");
                row.style.marginTop = 3;
                row.style.marginBottom = 2;
                row.style.marginLeft = 0;
                row.style.paddingLeft = 0;
                row.style.borderLeftWidth = 0;
                List<UIWPlannedOperation> members = operationsByGroup[entry.GroupKey];
                int selectedCount = 0;
                for (int i = 0; i < members.Count; i++)
                    if (selectedOperationIds.Contains(members[i].Id)) selectedCount++;
                toggle.SetValueWithoutNotify(selectedCount == members.Count);
                toggle.showMixedValue = selectedCount > 0 && selectedCount < members.Count;
                toggle.tooltip = selectedCount == 0 ? "No changes in this group selected." :
                    selectedCount == members.Count ? "All changes in this group selected." : selectedCount + " of " + members.Count + " changes selected.";
                row.Q<Label>("label").text = entry.Title;
                row.Q<Label>("label").style.unityFontStyleAndWeight = FontStyle.Bold;
                row.Q<Label>("summary").text = selectedCount > 0 && selectedCount < members.Count
                    ? "Partially selected  ·  " + entry.Summary
                    : entry.Summary;
            }
            else
            {
                row.style.marginTop = 0;
                row.style.marginBottom = 0;
                if (entry.Depth > 0)
                {
                    row.AddToClassList("uiw-plan-child");
                    row.style.borderLeftWidth = 1;
                    row.style.borderLeftColor = EditorGUIUtility.isProSkin
                        ? new Color(0.38f, 0.38f, 0.38f)
                        : new Color(0.68f, 0.68f, 0.68f);
                    row.style.marginLeft = 16;
                    row.style.paddingLeft = 3;
                }
                else
                {
                    row.style.borderLeftWidth = 0;
                    row.style.marginLeft = 0;
                    row.style.paddingLeft = 0;
                }
                row.Q<Label>("label").style.unityFontStyleAndWeight = FontStyle.Normal;
                UIWPlannedOperation operation = entry.Operation;
                toggle.SetValueWithoutNotify(selectedOperationIds.Contains(operation.Id));
                toggle.showMixedValue = false;
                toggle.tooltip = "Select this change.";
                row.Q<Label>("label").text = operation.DisplayLabel;
                row.Q<Label>("summary").text = operation.DisplaySummary;
                row.tooltip = operation.DisplaySummary;
            }
        }

        private void RefilterOperations(string query)
        {
            if (result == null || operationList == null) return;
            operationSearchQuery = query ?? string.Empty;
            BuildOperationRows(operationSearchQuery);
            selectedOperation = null;
            operationList.Rebuild();
            operationList.style.height = Math.Min(240, Math.Max(76, operationRows.Count * 38));
            RenderOperationDetail();
        }

        private void BuildOperationRows(string query)
        {
            operationRows.Clear();
            operationsByGroup.Clear();
            operationsById.Clear();
            if (result == null) return;

            for (int i = 0; i < result.Operations.Count; i++)
            {
                UIWPlannedOperation operation = result.Operations[i];
                operationsById[operation.Id] = operation;
                if (string.IsNullOrWhiteSpace(operation.SelectionGroupKey)) continue;
                List<UIWPlannedOperation> group;
                if (!operationsByGroup.TryGetValue(operation.SelectionGroupKey, out group))
                {
                    group = new List<UIWPlannedOperation>();
                    operationsByGroup.Add(operation.SelectionGroupKey, group);
                }
                group.Add(operation);
            }

            var emittedGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < result.Operations.Count; i++)
            {
                UIWPlannedOperation operation = result.Operations[i];
                if (string.IsNullOrWhiteSpace(operation.SelectionGroupKey))
                {
                    if (MatchesOperation(operation, query)) operationRows.Add(CreateOperationRow(operation, 0));
                    continue;
                }

                string groupKey = operation.SelectionGroupKey;
                if (!emittedGroups.Add(groupKey)) continue;
                List<UIWPlannedOperation> group = operationsByGroup[groupKey];
                bool groupTitleMatches = string.IsNullOrWhiteSpace(query) ||
                    operation.SelectionGroupLabel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                int matchingCount = 0;
                for (int g = 0; g < group.Count; g++)
                    if (groupTitleMatches || MatchesOperation(group[g], query)) matchingCount++;
                if (matchingCount == 0) continue;

                bool showChildren = expandedGroupKeys.Contains(groupKey) || !string.IsNullOrWhiteSpace(query);
                operationRows.Add(new UIWPlanRow
                {
                    IsGroup = true,
                    IsExpanded = showChildren,
                    GroupKey = groupKey,
                    Title = operation.SelectionGroupLabel,
                    Summary = DescribeGroup(group, matchingCount),
                    Depth = 0
                });
                if (showChildren)
                    for (int g = 0; g < group.Count; g++)
                        if (groupTitleMatches || MatchesOperation(group[g], query))
                            operationRows.Add(CreateOperationRow(group[g], 1));
            }
        }

        private static UIWPlanRow CreateOperationRow(UIWPlannedOperation operation, int depth)
        {
            return new UIWPlanRow
            {
                Operation = operation,
                Title = operation.DisplayLabel,
                Summary = operation.DisplaySummary,
                Depth = depth
            };
        }

        private static bool MatchesOperation(UIWPlannedOperation operation, string query)
        {
            return string.IsNullOrWhiteSpace(query) ||
                operation.DisplayLabel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                operation.DisplaySummary.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (!string.IsNullOrEmpty(operation.SelectionGroupLabel) && operation.SelectionGroupLabel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string DescribeGroup(List<UIWPlannedOperation> group, int visibleCount)
        {
            var objects = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < group.Count; i++)
                if (group[i].Id.StartsWith("element:", StringComparison.Ordinal)) objects.Add(group[i].TargetId);
            if (objects.Count == 0)
                return group.Count + (group.Count == 1 ? " scene setup change" : " scene setup changes") +
                    (visibleCount < group.Count ? "  ·  " + visibleCount + " shown by search" : "");
            string itemWord = objects.Count == 1 ? "UI part" : "UI parts";
            string changeWord = group.Count == 1 ? "change" : "changes";
            return objects.Count + " " + itemWord + "  ·  " + group.Count + " " + changeWord +
                (visibleCount < group.Count ? "  ·  " + visibleCount + " shown by search" : "");
        }

        private void SetBuildGroupSelected(string groupKey, bool selected)
        {
            List<UIWPlannedOperation> group;
            if (!operationsByGroup.TryGetValue(groupKey, out group)) return;
            for (int i = 0; i < group.Count; i++)
                SetOperationSelected(group[i], selected);
        }

        private void BuildSelected()
        {
            if (source == null || result == null || result.HasErrors || selectedOperationIds.Count == 0 || UIWBuildProgressWindow.IsRunning)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                buildActionHelp.text = "Exit Play Mode before building so the scene changes can be recorded and undone.";
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            var reviewedSelection = new HashSet<string>(selectedOperationIds, StringComparer.Ordinal);
            UIWPreflightResult refreshed = UIWPreflight.Analyze(source, scene);
            bool stale = source.text != analyzedDocumentText || scene.path != analyzedScenePath ||
                scene.handle != analyzedSceneHandle || !PlansMatch(result, refreshed);
            if (stale)
            {
                Analyze();
                selectedOperationIds.IntersectWith(reviewedSelection);
                operationList?.Rebuild();
                UpdateSelectionReview();
                buildActionHelp.text = "The document or target scene changed since analysis. The plan was refreshed; review the changes and click Build again.";
                workflowStatus.text = "PLAN REFRESHED  ·  Review the updated selection before building.";
                return;
            }

            if (refreshed.HasErrors)
            {
                Analyze();
                buildActionHelp.text = "The refreshed plan has errors. Resolve them before building.";
                return;
            }

            var selection = new HashSet<string>(selectedOperationIds, StringComparer.Ordinal);
            if (!IsSelectionValid(refreshed, selection, out string selectionError))
            {
                buildActionHelp.text = selectionError;
                UpdateSelectionReview();
                return;
            }
            List<UIWBuildStep> steps;
            string error;
            if (!UIWBuildExecutor.TryCreateSteps(refreshed.Document, scene, selection, out steps, out error))
            {
                buildActionHelp.text = error;
                return;
            }

            buildSelectedButton.SetEnabled(false);
            buildActionHelp.text = "Building the reviewed selection. You can cancel; cancellation rolls back this build.";
            rootVisualElement.SetEnabled(false);
            UIWBuildProgressWindow.StartBuild(steps, scene, (success, message) =>
            {
                if (rootVisualElement != null) rootVisualElement.SetEnabled(true);
                UpdateSelectionReview();
                if (buildActionHelp != null) buildActionHelp.text = message;
                if (workflowStatus != null) workflowStatus.text = success
                    ? "BUILD COMPLETE  ·  The scene is unsaved; use Unity Undo to revert the build."
                    : "BUILD STOPPED  ·  Review the build result and any issues above.";
            });
        }

        private static bool PlansMatch(UIWPreflightResult left, UIWPreflightResult right)
        {
            if (left == null || right == null || left.HasErrors != right.HasErrors ||
                left.Operations.Count != right.Operations.Count || left.Diagnostics.Count != right.Diagnostics.Count) return false;
            for (int i = 0; i < left.Diagnostics.Count; i++)
            {
                UIWPreflightDiagnostic a = left.Diagnostics[i];
                UIWPreflightDiagnostic b = right.Diagnostics[i];
                if (a.Code != b.Code || a.Location != b.Location || a.Message != b.Message || a.Severity != b.Severity) return false;
            }
            for (int i = 0; i < left.Operations.Count; i++)
            {
                UIWPlannedOperation a = left.Operations[i];
                UIWPlannedOperation b = right.Operations[i];
                if (a.Id != b.Id || a.Kind != b.Kind || a.Summary != b.Summary || a.DependsOn.Count != b.DependsOn.Count) return false;
                for (int d = 0; d < a.DependsOn.Count; d++)
                    if (a.DependsOn[d] != b.DependsOn[d]) return false;
            }
            return true;
        }

        private static bool IsSelectionValid(UIWPreflightResult plan, HashSet<string> selection, out string error)
        {
            error = null;
            var known = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.Operations.Count; i++) known.Add(plan.Operations[i].Id);
            foreach (string selectedId in selection)
                if (!known.Contains(selectedId))
                {
                    error = "The selection no longer matches the analyzed plan. Analyze again and review the refreshed changes.";
                    return false;
                }
            for (int i = 0; i < plan.Operations.Count; i++)
            {
                UIWPlannedOperation operation = plan.Operations[i];
                if (!selection.Contains(operation.Id)) continue;
                for (int d = 0; d < operation.DependsOn.Count; d++)
                    if (known.Contains(operation.DependsOn[d]) && !selection.Contains(operation.DependsOn[d]))
                    {
                        error = "The selection is missing a required change for " + operation.DisplayLabel + ". Adjust the selection, then build again.";
                        return false;
                    }
            }
            return true;
        }

        private void SetAllOperationsSelected(bool selected)
        {
            if (result == null || result.HasErrors && selected) return;
            selectedOperationIds.Clear();
            if (selected)
                for (int i = 0; i < result.Operations.Count; i++)
                    SetOperationSelected(result.Operations[i], true);
            operationList?.Rebuild();
            UpdateSelectionReview();
        }

        private void SetOperationSelected(UIWPlannedOperation operation, bool selected)
        {
            if (operation == null) return;
            var pending = new Queue<UIWPlannedOperation>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            pending.Enqueue(operation);
            while (pending.Count > 0)
            {
                UIWPlannedOperation current = pending.Dequeue();
                if (current == null || !visited.Add(current.Id)) continue;
                if (selected)
                {
                    selectedOperationIds.Add(current.Id);
                    for (int i = 0; i < current.RequiredByOperationIds.Count; i++)
                    {
                        UIWPlannedOperation owner = FindOperation(current.RequiredByOperationIds[i]);
                        if (owner != null) pending.Enqueue(owner);
                    }
                    for (int i = 0; i < current.DependsOn.Count; i++)
                    {
                        UIWPlannedOperation dependency = FindOperation(current.DependsOn[i]);
                        if (dependency != null) pending.Enqueue(dependency);
                    }
                }
                else
                {
                    selectedOperationIds.Remove(current.Id);
                    for (int i = 0; i < current.RequiredByOperationIds.Count; i++)
                    {
                        UIWPlannedOperation dependent = FindOperation(current.RequiredByOperationIds[i]);
                        if (dependent != null) pending.Enqueue(dependent);
                    }
                    foreach (UIWPlannedOperation candidate in operationsById.Values)
                        if (candidate.DependsOn.Contains(current.Id)) pending.Enqueue(candidate);
                    // If an owner is disabled, drop a prerequisite only when no other selected owner needs it.
                    for (int i = 0; i < current.DependsOn.Count; i++)
                    {
                        UIWPlannedOperation dependency = FindOperation(current.DependsOn[i]);
                        if (dependency == null || !IsRequiredBySelectedOperation(dependency)) pending.Enqueue(dependency);
                    }
                }
            }
        }

        private bool IsRequiredBySelectedOperation(UIWPlannedOperation dependency)
        {
            for (int i = 0; i < dependency.RequiredByOperationIds.Count; i++)
                if (selectedOperationIds.Contains(dependency.RequiredByOperationIds[i])) return true;
            // Non-RequireComponent graph edges (Canvas, parent, EventSystem) also need to remain selected.
            foreach (UIWPlannedOperation candidate in operationsById.Values)
                if (selectedOperationIds.Contains(candidate.Id) && candidate.DependsOn.Contains(dependency.Id)) return true;
            return false;
        }

        private static bool IsInsideControl(VisualElement target, VisualElement row)
        {
            while (target != null && target != row)
            {
                if (target is Toggle || target is Foldout || target is Button) return true;
                target = target.parent;
            }
            return false;
        }

        private void ToggleBuildGroupExpanded(string groupKey)
        {
            if (!expandedGroupKeys.Add(groupKey)) expandedGroupKeys.Remove(groupKey);
            BuildOperationRows(operationSearchQuery);
            operationList?.Rebuild();
            if (operationList != null) operationList.style.height = Math.Min(240, Math.Max(76, operationRows.Count * 38));
        }

        private void UpdateSelectionReview()
        {
            if (selectionSummary == null) return;
            int total = result == null ? 0 : result.Operations.Count;
            int selectedCount = result == null ? 0 : selectedOperationIds.Count;
            selectionSummary.text = selectedCount + " of " + total + " changes selected. Checking a group includes all of its listed UI parts.";
            if (selectAllToggle != null)
            {
                selectAllToggle.SetValueWithoutNotify(total > 0 && selectedCount == total);
                selectAllToggle.showMixedValue = selectedCount > 0 && selectedCount < total;
                selectAllToggle.SetEnabled(result != null && !result.HasErrors && total > 0);
            }
            string firstConflict = null;
            int conflictCount = 0;
            if (result != null)
            {
                for (int i = 0; i < result.Operations.Count; i++)
                {
                    UIWPlannedOperation operation = result.Operations[i];
                    if (!selectedOperationIds.Contains(operation.Id)) continue;
                    for (int d = 0; d < operation.DependsOn.Count; d++)
                    {
                        string dependencyId = operation.DependsOn[d];
                        if (!selectedOperationIds.Contains(dependencyId) && knownOperationIds.Contains(dependencyId))
                        {
                            conflictCount++;
                            if (firstConflict == null)
                            {
                                UIWPlannedOperation dependency = FindOperation(dependencyId);
                                string reason;
                                operation.DependencyReasons.TryGetValue(dependencyId, out reason);
                                firstConflict = operation.DisplayLabel + " needs " + (dependency == null ? "another related change" : dependency.DisplayLabel) +
                                    (string.IsNullOrWhiteSpace(reason) ? "." : ". " + reason);
                            }
                        }
                    }
                }
            }

            if (selectionDependencyHelp != null)
            {
                selectionDependencyHelp.text = conflictCount == 0
                    ? string.Empty
                    : "A selected change needs another scene change first. Include the required change or clear the dependent change. Example: " + firstConflict;
                selectionDependencyHelp.style.display = conflictCount == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (buildSelectedButton != null)
            {
                buildSelectedButton.SetEnabled(result != null && !result.HasErrors && selectedCount > 0 && conflictCount == 0 && !UIWBuildProgressWindow.IsRunning);
                buildSelectedButton.tooltip = conflictCount > 0
                    ? "Include the required scene changes before building."
                    : "Add or update the checked UI parts in the open scene. You can Undo this action.";
            }
            if (buildActionHelp != null && result != null && !result.HasErrors && result.Operations.Count > 0)
            {
                buildActionHelp.text = conflictCount > 0
                    ? "Include the required scene changes shown above before building."
                    : "Only checked changes will be applied. The scene will stay unsaved until you save it; use Unity Undo to reverse this build.";
            }
        }

        private void RenderOperationDetail()
        {
            if (operationDetail == null) return;
            operationDetail.Clear();
            if (selectedOperation == null)
            {
                var hint = new Label("Select a change to inspect its object, planned values, and required changes.");
                hint.style.opacity = 0.75f;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.width = Length.Percent(100);
                operationDetail.Add(hint);
                return;
            }

            bool isElementOperation = selectedOperation.Id.StartsWith("element:", StringComparison.Ordinal);
            bool isConfiguredComponent = selectedOperation.Id.StartsWith("configured:", StringComparison.Ordinal);
            string titleText = selectedOperation.DisplayLabel;
            int colon = titleText.IndexOf(": ", StringComparison.Ordinal);
            if (colon >= 0) titleText = titleText.Substring(colon + 2);
            var title = new Label(titleText);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.fontSize = 14;
            title.style.marginTop = 2;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.flexShrink = 1;
            title.style.width = Length.Percent(100);
            operationDetail.Add(title);

            var summary = new Label(GetFriendlyOperationAction(selectedOperation) + " · " + GetInspectorSummary(selectedOperation, isConfiguredComponent));
            summary.style.opacity = 0.78f;
            summary.style.whiteSpace = WhiteSpace.Normal;
            summary.style.minWidth = 0;
            summary.style.width = Length.Percent(100);
            summary.style.marginBottom = 3;
            operationDetail.Add(summary);

            AddInspectorSection("GameObject");
            UIWElement targetElement = FindDocumentElement(selectedOperation.TargetId);
            AddInspectorRow("Name", targetElement == null ? GetTargetName(selectedOperation) : ElementName(targetElement));
            if (isElementOperation && targetElement != null)
                AddInspectorRow("UI element", targetElement.type);
            else if (isConfiguredComponent)
                AddInspectorRow("Component", FindConfiguredComponentName(selectedOperation));
            else if (selectedOperation.Id.StartsWith("requirecomponent:", StringComparison.Ordinal))
                AddInspectorRow("Component", GetRequiredComponentName(selectedOperation));

            if (isElementOperation && targetElement != null)
            {
                AddInspectorSection("Rect Transform");
                AddInspectorRow("Parent", GetDocumentObjectName(targetElement.parentId));
                AddInspectorRow("Position", FormatInspectorNumber(targetElement.positionX) + ", " + FormatInspectorNumber(targetElement.positionY) + " canvas units");
                AddInspectorRow("Size", FormatInspectorNumber(targetElement.width) + " × " + FormatInspectorNumber(targetElement.height) + " canvas units");
                AddInspectorRow("Anchors", "Center");
                AddInspectorRow("Pivot", "Center");
                AddInspectorSection("Appearance");
                AddInspectorRow("Color", FormatInspectorColor(targetElement.color));

                if (targetElement.type == "Text")
                {
                    AddInspectorSection("Text");
                    AddInspectorRow("Content", string.IsNullOrEmpty(targetElement.text) ? "(empty)" : targetElement.text);
                    AddInspectorRow("Font size", targetElement.fontSize.ToString());
                }
                else if (targetElement.type == "Button")
                {
                    AddInspectorSection("Button");
                    AddInspectorRow("Label", string.IsNullOrEmpty(targetElement.text) ? "Icon button · no text label" : targetElement.text);
                }
                else if (targetElement.type == "Image")
                {
                    AddInspectorSection("Image");
                    AddInspectorRow("Sprite asset", targetElement.spritePath);
                }
            }
            else if (result != null && result.Document != null && result.Document.canvas != null && selectedOperation.TargetId == result.Document.canvas.id)
            {
                AddInspectorSection("Canvas");
                AddInspectorRow("Render mode", "Screen Space Overlay");
                AddInspectorRow("Scale mode", "Scale With Screen Size");
                AddInspectorRow("Reference resolution", result.Document.canvas.referenceWidth + " × " + result.Document.canvas.referenceHeight);
            }

            List<UIWScriptField> configuredFields = FindConfiguredFields(selectedOperation);
            if (configuredFields != null && configuredFields.Count > 0)
            {
                selectedDetailFields = configuredFields;
                var properties = new Foldout
                {
                    text = FindConfiguredComponentName(selectedOperation) + " · Properties (" + configuredFields.Count + ")",
                    value = configuredFields.Count <= 8
                };
                var propertyList = new ListView(configuredFields, 40, MakePropertyDetailRow, BindPropertyDetailRow)
                {
                    selectionType = SelectionType.None,
                    horizontalScrollingEnabled = false,
                    virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
                };
                propertyList.style.minWidth = 0;
                propertyList.style.width = Length.Percent(100);
                propertyList.style.flexShrink = 1;
                propertyList.style.height = Math.Min(240, Math.Max(40, configuredFields.Count * 40));
                properties.Add(propertyList);
                operationDetail.Add(properties);
            }

            if (selectedOperation.DependsOn.Count > 0)
            {
                AddInspectorSection("Required changes");
                for (int i = 0; i < selectedOperation.DependsOn.Count; i++)
                {
                    string dependencyId = selectedOperation.DependsOn[i];
                    UIWPlannedOperation dependency = FindOperation(dependencyId);
                    if (dependency == null) continue;
                    string reason;
                    selectedOperation.DependencyReasons.TryGetValue(dependencyId, out reason);
                    AddRelatedOperation(dependency, reason, "Open the required change details.");
                }
            }
            if (selectedOperation.RequiredByOperationIds.Count > 0)
            {
                AddInspectorSection("Used by");
                for (int i = 0; i < selectedOperation.RequiredByOperationIds.Count; i++)
                {
                    string ownerId = selectedOperation.RequiredByOperationIds[i];
                    UIWPlannedOperation owner = FindOperation(ownerId);
                    if (owner == null) continue;
                    AddRelatedOperation(owner, "This change needs the component shown above.", "Open the change that uses this component.");
                }
            }

            technicalDetailsFoldout = new Foldout { text = "Technical details", value = false };
            var targetIdDetail = new Label("UI document object ID: " + selectedOperation.TargetId);
            targetIdDetail.style.whiteSpace = WhiteSpace.Normal;
            targetIdDetail.style.minWidth = 0;
            var operationIdDetail = new Label("Build operation ID: " + selectedOperation.Id);
            operationIdDetail.style.whiteSpace = WhiteSpace.Normal;
            operationIdDetail.style.minWidth = 0;
            technicalDetailsFoldout.Add(targetIdDetail);
            technicalDetailsFoldout.Add(operationIdDetail);
            var rawSummary = new Label(selectedOperation.Summary);
            rawSummary.style.whiteSpace = WhiteSpace.Normal;
            rawSummary.style.minWidth = 0;
            technicalDetailsFoldout.Add(rawSummary);
            operationDetail.Add(technicalDetailsFoldout);
        }

        private void AddInspectorSection(string title)
        {
            var heading = new Label(title);
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.fontSize = 12;
            heading.style.marginTop = 5;
            heading.style.marginBottom = 2;
            heading.style.paddingTop = 3;
            heading.style.borderTopWidth = 1;
            heading.style.borderTopColor = EditorGUIUtility.isProSkin ? new Color(0.28f, 0.28f, 0.28f) : new Color(0.72f, 0.72f, 0.72f);
            operationDetail.Add(heading);
        }

        private string GetInspectorSummary(UIWPlannedOperation operation, bool configuredComponent)
        {
            if (configuredComponent)
                return "Configures the " + FindConfiguredComponentName(operation) + " component on this GameObject.";
            if (operation != null && operation.Id.StartsWith("element:", StringComparison.Ordinal))
            {
                UIWElement element = FindDocumentElement(operation.TargetId);
                string verb = operation.Kind == "Add" ? "Creates" : "Updates";
                if (element != null && element.type == "Node")
                    return verb + " this UI GameObject under its parent. Attached components appear as separate changes.";
                return verb + " this " + (element == null ? "UI" : element.type) + " GameObject under its parent, using the layout and values below.";
            }
            if (operation != null && operation.Id.StartsWith("canvas:", StringComparison.Ordinal))
                return operation.Kind == "Add" ? "Creates the Canvas that holds this UI." : "Updates the Canvas used by this UI.";
            if (operation != null && operation.Kind == "Unity dependency")
                return "Unity adds this required component when the related component is attached.";
            return operation == null ? string.Empty : operation.DisplaySummary;
        }

        private VisualElement MakePropertyDetailRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 34;
            row.style.minWidth = 0;
            row.style.width = Length.Percent(100);
            row.style.paddingTop = 2;
            row.style.paddingBottom = 2;
            var property = new Label { name = "property" };
            property.style.width = Length.Percent(42);
            property.style.minWidth = 76;
            property.style.flexShrink = 0;
            property.style.whiteSpace = WhiteSpace.Normal;
            row.Add(property);
            var value = new Label { name = "value" };
            value.style.flexGrow = 1;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            value.style.whiteSpace = WhiteSpace.Normal;
            row.Add(value);
            return row;
        }

        private void BindPropertyDetailRow(VisualElement row, int index)
        {
            if (selectedDetailFields == null || index < 0 || index >= selectedDetailFields.Count) return;
            UIWScriptField field = selectedDetailFields[index];
            Label property = row.Q<Label>("property");
            Label value = row.Q<Label>("value");
            property.text = field == null ? "(unknown property)" : HumanizePropertyPath(field.property ?? string.Empty);
            value.text = GetReadablePropertyValue(field);
            if (field != null) property.tooltip = field.property;
        }

        private void AddInspectorRow(string labelText, string valueText)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 1;
            row.style.marginBottom = 1;
            row.style.minWidth = 0;
            row.style.width = Length.Percent(100);

            var label = new Label(labelText);
            label.style.width = 112;
            label.style.minWidth = 80;
            label.style.flexShrink = 0;
            label.style.opacity = 0.72f;
            label.style.whiteSpace = WhiteSpace.Normal;
            row.Add(label);

            var value = new Label(string.IsNullOrEmpty(valueText) ? "(not set)" : valueText);
            value.style.flexGrow = 1;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            value.style.whiteSpace = WhiteSpace.Normal;
            row.Add(value);
            operationDetail.Add(row);
        }

        private void AddRelatedOperation(UIWPlannedOperation related, string reason, string tooltip)
        {
            var item = new VisualElement();
            item.style.flexDirection = FlexDirection.Column;
            item.style.minWidth = 0;
            item.style.width = Length.Percent(100);
            item.style.marginLeft = 8;
            item.style.marginTop = 2;
            item.style.marginBottom = 4;
            item.style.paddingLeft = 7;
            item.style.borderLeftWidth = 2;
            item.style.borderLeftColor = EditorGUIUtility.isProSkin ? new Color(0.38f, 0.38f, 0.38f) : new Color(0.62f, 0.62f, 0.62f);

            string operationId = related.Id;
            var link = new UnityEngine.UIElements.Button(() => FocusOperation(operationId)) { text = related.DisplayLabel };
            link.tooltip = tooltip;
            link.style.alignSelf = Align.Stretch;
            link.style.minWidth = 0;
            link.style.width = Length.Percent(100);
            item.Add(link);

            if (!string.IsNullOrWhiteSpace(reason))
            {
                var explanation = new Label(reason);
                explanation.style.whiteSpace = WhiteSpace.Normal;
                explanation.style.marginLeft = 4;
                explanation.style.opacity = 0.8f;
                item.Add(explanation);
            }
            operationDetail.Add(item);
        }

        private UIWElement FindDocumentElement(string id)
        {
            if (result == null || result.Document == null || result.Document.elements == null || string.IsNullOrEmpty(id)) return null;
            if (indexedDocument != result.Document)
            {
                indexedDocument = result.Document;
                documentElementsById.Clear();
                for (int i = 0; i < result.Document.elements.Count; i++)
                {
                    UIWElement element = result.Document.elements[i];
                    if (element != null && !string.IsNullOrEmpty(element.id)) documentElementsById[element.id] = element;
                }
            }
            UIWElement found;
            return documentElementsById.TryGetValue(id, out found) ? found : null;
        }

        private string GetDocumentObjectName(string id)
        {
            if (result == null || result.Document == null || string.IsNullOrEmpty(id) || result.Document.canvas == null) return "Scene root";
            if (id == result.Document.canvas.id) return "Canvas · " + result.Document.name;
            UIWElement parent = FindDocumentElement(id);
            return parent == null ? "(parent not found)" : ElementName(parent);
        }

        private List<UIWScriptField> FindConfiguredFields(UIWPlannedOperation operation)
        {
            if (result == null || result.Document == null || result.Document.elements == null || operation == null) return null;
            UIWElement element = FindDocumentElement(operation.TargetId);
            if (element == null) return null;
            string scriptPrefix = "configured:" + operation.TargetId + ":script:";
            string componentPrefix = "configured:" + operation.TargetId + ":component:";
            List<UIWComponentConfig> configs;
            string prefix;
            if (operation.Id.StartsWith(scriptPrefix, StringComparison.Ordinal)) { configs = element.scripts; prefix = scriptPrefix; }
            else if (operation.Id.StartsWith(componentPrefix, StringComparison.Ordinal)) { configs = element.components; prefix = componentPrefix; }
            else return null;
            if (configs == null) return null;
            string className = operation.Id.Substring(prefix.Length);
            for (int i = 0; i < configs.Count; i++)
                if (configs[i] != null && string.Equals(configs[i].className, className, StringComparison.Ordinal)) return configs[i].fields;
            return null;
        }

        private string FindConfiguredComponentName(UIWPlannedOperation operation)
        {
            if (operation == null) return "Component";
            string scriptPrefix = "configured:" + operation.TargetId + ":script:";
            string componentPrefix = "configured:" + operation.TargetId + ":component:";
            if (operation.Id.StartsWith(scriptPrefix, StringComparison.Ordinal)) return ShortTypeName(operation.Id.Substring(scriptPrefix.Length));
            if (operation.Id.StartsWith(componentPrefix, StringComparison.Ordinal)) return ShortTypeName(operation.Id.Substring(componentPrefix.Length));
            return "Component";
        }

        private static string GetRequiredComponentName(UIWPlannedOperation operation)
        {
            if (operation == null || string.IsNullOrEmpty(operation.Id)) return "Required component";
            int separator = operation.Id.LastIndexOf(':');
            return separator < 0 ? "Required component" : ShortTypeName(operation.Id.Substring(separator + 1));
        }

        private static string GetFriendlyOperationAction(UIWPlannedOperation operation)
        {
            if (operation == null) return "Change";
            if (operation.Kind == "Unity dependency") return "Add automatically (required)";
            if (operation.Kind == "Add component") return "Add component";
            if (operation.Kind == "Update component") return "Update component";
            if (operation.Kind == "Disable") return "Disable";
            if (operation.Kind == "Add" || operation.Kind == "Update") return operation.Kind;
            if (operation.Kind.StartsWith("Keep", StringComparison.Ordinal)) return "Keep existing setup";
            return operation.Kind;
        }

        private static string ShortTypeName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "Component";
            int separator = Math.Max(fullName.LastIndexOf('.'), fullName.LastIndexOf('+'));
            return separator >= 0 ? fullName.Substring(separator + 1) : fullName;
        }

        private string GetReadablePropertyValue(UIWScriptField field)
        {
            if (field == null || string.IsNullOrEmpty(field.value)) return "(not set)";
            if (field.kind == "element")
            {
                UIWElement referenced = FindDocumentElement(field.value);
                return referenced == null ? "(unresolved UI object)" : ElementName(referenced);
            }
            if (field.kind == "component")
                return ShortTypeName(field.targetComponent ?? field.value);
            if (field.kind == "vector2" || field.kind == "vector3" || field.kind == "vector4" || field.kind == "vector2Int" || field.kind == "vector3Int" || field.kind == "rect" || field.kind == "rectInt" || field.kind == "color")
                return "(" + field.value.Replace(",", ", ") + ")";
            return field.value;
        }

        private static string HumanizePropertyPath(string path)
        {
            string[] segments = path.Split('.');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (segment.StartsWith("m_", StringComparison.Ordinal)) segment = segment.Substring(2);
                var readable = new System.Text.StringBuilder(segment.Length + 8);
                for (int c = 0; c < segment.Length; c++)
                {
                    char current = segment[c];
                    if (current == '_') { readable.Append(' '); continue; }
                    if (c > 0 && char.IsUpper(current) && char.IsLower(segment[c - 1])) readable.Append(' ');
                    readable.Append(current);
                }
                segments[i] = readable.ToString();
            }
            return string.Join(" · ", segments);
        }

        private static string ElementName(UIWElement element)
        {
            return element == null ? "(unnamed)" : string.IsNullOrWhiteSpace(element.name) ? element.type : element.name;
        }

        private static string FormatInspectorNumber(float value)
        {
            return value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string FormatInspectorColor(float[] color)
        {
            if (color == null || color.Length < 4) return "(not set)";
            return "R " + FormatInspectorNumber(color[0]) + " · G " + FormatInspectorNumber(color[1]) +
                " · B " + FormatInspectorNumber(color[2]) + " · A " + FormatInspectorNumber(color[3]);
        }

        private UIWPlannedOperation FindOperation(string id)
        {
            UIWPlannedOperation operation;
            return operationsById.TryGetValue(id, out operation) ? operation : null;
        }

        private string GetTargetName(UIWPlannedOperation operation)
        {
            UIWElement element = operation == null ? null : FindDocumentElement(operation.TargetId);
            if (element != null) return string.IsNullOrWhiteSpace(element.name) ? element.type : element.name + " (" + element.type + ")";
            return operation.TargetId == (result == null || result.Document == null ? string.Empty : result.Document.canvas.id)
                ? "Canvas" : "Scene input setup";
        }

        private void FocusOperation(string id)
        {
            UIWPlannedOperation target = FindOperation(id);
            if (target == null || operationList == null) return;
            operationSearchQuery = string.Empty;
            operationSearchField?.SetValueWithoutNotify(string.Empty);
            if (!string.IsNullOrWhiteSpace(target.SelectionGroupKey)) expandedGroupKeys.Add(target.SelectionGroupKey);
            BuildOperationRows(operationSearchQuery);
            operationList.Rebuild();
            operationList.style.height = Math.Min(240, Math.Max(76, operationRows.Count * 38));
            for (int i = 0; i < operationRows.Count; i++)
            {
                if (operationRows[i].Operation != target) continue;
                operationList.SetSelection(i);
                selectedOperation = target;
                RenderOperationDetail();
                return;
            }
        }

        private void AddStatusPanel(string state, string document, string[] counts, StatusTone tone)
        {
            Color accent;
            Color background;
            GetStatusColors(tone, out accent, out background);
            var panel = new VisualElement();
            panel.style.flexDirection = FlexDirection.Row;
            panel.style.alignItems = Align.Center;
            panel.style.paddingLeft = 9;
            panel.style.paddingRight = 9;
            panel.style.paddingTop = 7;
            panel.style.paddingBottom = 7;
            panel.style.marginBottom = 4;
            panel.style.borderLeftWidth = 3;
            panel.style.borderLeftColor = accent;
            panel.style.backgroundColor = background;

            var stateLabel = new Label(state);
            stateLabel.style.minWidth = 112;
            stateLabel.style.fontSize = 12;
            stateLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            stateLabel.style.color = accent;
            panel.Add(stateLabel);

            var details = new VisualElement();
            details.style.flexDirection = FlexDirection.Column;
            details.style.flexGrow = 1;
            var documentLabel = new Label(document);
            documentLabel.style.fontSize = 12;
            documentLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            documentLabel.style.whiteSpace = WhiteSpace.Normal;
            details.Add(documentLabel);
            if (counts != null && counts.Length > 0)
            {
                var countRow = new VisualElement();
                countRow.style.flexDirection = FlexDirection.Row;
                countRow.style.flexWrap = Wrap.Wrap;
                countRow.style.marginTop = 5;
                for (int i = 0; i < counts.Length; i++)
                {
                    StatusTone countTone = StatusTone.Neutral;
                    if (i == 0) countTone = CountDiagnostics(UIWDiagnosticSeverity.Error) == 0 ? StatusTone.Success : StatusTone.Error;
                    else if (i == 1 && CountDiagnostics(UIWDiagnosticSeverity.Warning) > 0) countTone = StatusTone.Warning;
                    else if (i == 3) countTone = StatusTone.Info;
                    AddCountBadge(countRow, counts[i], countTone);
                }
                details.Add(countRow);
            }
            panel.Add(details);
            resultSummary.Add(panel);
        }

        private static void AddCountBadge(VisualElement parent, string text, StatusTone tone)
        {
            Color accent;
            Color background;
            GetStatusColors(tone, out accent, out background);
            var badge = new Label(text);
            badge.style.fontSize = 11;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.color = accent;
            badge.style.backgroundColor = background;
            badge.style.paddingLeft = 6;
            badge.style.paddingRight = 6;
            badge.style.paddingTop = 3;
            badge.style.paddingBottom = 3;
            badge.style.marginRight = 5;
            badge.style.marginBottom = 3;
            parent.Add(badge);
        }

        private static void GetStatusColors(StatusTone tone, out Color accent, out Color background)
        {
            bool dark = EditorGUIUtility.isProSkin;
            if (tone == StatusTone.Error)
            {
                accent = dark ? new Color(0.78f, 0.43f, 0.40f) : new Color(0.62f, 0.20f, 0.18f);
                background = dark ? new Color(0.19f, 0.13f, 0.13f) : new Color(0.96f, 0.91f, 0.90f);
            }
            else if (tone == StatusTone.Warning)
            {
                accent = dark ? new Color(0.78f, 0.65f, 0.38f) : new Color(0.55f, 0.39f, 0.12f);
                background = dark ? new Color(0.19f, 0.17f, 0.12f) : new Color(0.96f, 0.94f, 0.87f);
            }
            else if (tone == StatusTone.Success)
            {
                accent = dark ? new Color(0.43f, 0.66f, 0.49f) : new Color(0.20f, 0.46f, 0.27f);
                background = dark ? new Color(0.12f, 0.18f, 0.14f) : new Color(0.92f, 0.96f, 0.92f);
            }
            else if (tone == StatusTone.Info)
            {
                accent = dark ? new Color(0.48f, 0.64f, 0.79f) : new Color(0.20f, 0.38f, 0.56f);
                background = dark ? new Color(0.13f, 0.17f, 0.22f) : new Color(0.91f, 0.94f, 0.97f);
            }
            else
            {
                accent = dark ? new Color(0.68f, 0.72f, 0.78f) : new Color(0.35f, 0.38f, 0.42f);
                background = dark ? new Color(0.17f, 0.18f, 0.20f) : new Color(0.93f, 0.94f, 0.95f);
            }
        }

        private void CopyDiagnostic(UIWPreflightDiagnostic diagnostic)
        {
            EditorGUIUtility.systemCopyBuffer = FormatDiagnosticForCopy(diagnostic);
        }

        private void CopyAllErrors()
        {
            if (result == null) return;
            var errors = new List<string>();
            for (int i = 0; i < result.Diagnostics.Count; i++)
                if (result.Diagnostics[i].Severity == UIWDiagnosticSeverity.Error)
                    errors.Add(FormatDiagnosticForCopy(result.Diagnostics[i]));
            if (errors.Count > 0)
            {
                EditorGUIUtility.systemCopyBuffer = string.Join("\n\n", errors.ToArray());
                if (copyAllErrorsButton != null) copyAllErrorsButton.text = "Copied";
            }
        }

        private string FormatDiagnosticForCopy(UIWPreflightDiagnostic diagnostic)
        {
            string documentPath = source == null ? "(none)" : AssetDatabase.GetAssetPath(source);
            string schema = result == null || result.Document == null ? "unknown" : result.Document.schemaVersion.ToString();
            return "UIWeaver analysis message (" + diagnostic.Severity + ")\nDocument: " + documentPath + "\nSchema: " + schema + "\nCode: " + diagnostic.Code +
                "\nLocation: " + diagnostic.Location + "\nMessage: " + diagnostic.Message;
        }

        private int CountDiagnostics(UIWDiagnosticSeverity severity)
        {
            int count = 0;
            for (int i = 0; i < result.Diagnostics.Count; i++)
                if (result.Diagnostics[i].Severity == severity) count++;
            return count;
        }

        private static HelpBoxMessageType ToHelpBoxType(UIWDiagnosticSeverity severity)
        {
            if (severity == UIWDiagnosticSeverity.Error) return HelpBoxMessageType.Error;
            if (severity == UIWDiagnosticSeverity.Warning) return HelpBoxMessageType.Warning;
            return HelpBoxMessageType.Info;
        }

        private enum StatusTone
        {
            Neutral,
            Success,
            Warning,
            Error,
            Info
        }
    }
}
