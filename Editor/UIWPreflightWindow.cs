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
            public string ParentId;
            public int TreeId;
            public string DisplayName;
            public bool IsCanvas;
            public bool IsSceneRoot;
            public bool IsGenerated;
            public UIWElement Element;
            public UIWPlannedOperation BackingOperation;
            public int OperationCount;
            public int SelectedOperationCount;
            public readonly List<UIWPlannedOperation> TargetOperations = new List<UIWPlannedOperation>();
            public List<UIWHierarchyEntry> Children = new List<UIWHierarchyEntry>();
        }

        // Legacy change-list row model is retained for the existing helper methods, but the active
        // review surface is the unified hierarchy tree.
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
            private Label scanNotice;
            private string scanError;
            private int scanSkipped;

            public UIWDocumentPickerPopup(Action<TextAsset> onSelected)
            {
                this.onSelected = onSelected;
                try
                {
                    string[] guids = AssetDatabase.FindAssets("t:TextAsset");
                    for (int i = 0; i < guids.Length; i++)
                    {
                        try
                        {
                            string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                            if (string.IsNullOrEmpty(assetPath) || !string.Equals(Path.GetExtension(assetPath), ".json", StringComparison.OrdinalIgnoreCase)) continue;
                            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
                            if (!IsUIWDocumentAsset(asset)) continue;
                            allDocuments.Add(new UIWDocumentPickerEntry { Asset = asset, AssetPath = assetPath });
                        }
                        catch (Exception)
                        {
                            // A single broken/importing asset must not prevent discovery of other documents.
                            scanSkipped++;
                        }
                    }
                    allDocuments.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.AssetPath, right.AssetPath));
                }
                catch (Exception exception)
                {
                    scanError = "UI document list could not be loaded (" + exception.GetType().Name + ").";
                }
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

                scanNotice = new Label();
                scanNotice.style.whiteSpace = WhiteSpace.Normal;
                scanNotice.style.fontSize = 10;
                scanNotice.style.opacity = 0.8f;
                scanNotice.style.display = scanSkipped > 0 || scanError != null ? DisplayStyle.Flex : DisplayStyle.None;
                scanNotice.text = scanError ?? (scanSkipped > 0 ? scanSkipped + " project asset(s) could not be checked; other documents are still available." : string.Empty);
                root.Add(scanNotice);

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
                if (row == null || index < 0 || index >= visibleDocuments.Count) return;
                UIWDocumentPickerEntry entry = visibleDocuments[index];
                if (entry == null) return;
                Label name = row.Q<Label>("document-name");
                Label path = row.Q<Label>("document-path");
                if (name != null) { name.text = Path.GetFileName(entry.AssetPath ?? string.Empty); name.tooltip = entry.AssetPath; }
                if (path != null) { path.text = entry.AssetPath ?? string.Empty; path.tooltip = entry.AssetPath; }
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
                        ? (scanError ?? (scanSkipped > 0
                            ? "No UIWeaver JSON documents were found. " + scanSkipped + " project asset(s) could not be checked."
                            : "No UIWeaver JSON documents were found in the project. Import a .json document with format \"uiw\" to use it here."))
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
        private Foldout sceneReferencesFoldout;
        private readonly Dictionary<string, UnityEngine.Object> sceneReferenceAssignments = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
        private string sceneReferenceDocumentText;
        private UIWPreflightResult result;
        private ScrollView mainContentScroll;
        private TwoPaneSplitView reviewSplitView;
        private ScrollView inspectorScroll;
        private VisualElement hierarchyPane;
        private VisualElement inspectorPane;
        private bool reviewSplitStacked;
        private bool reviewSplitInitialized;
        private bool? reviewHeaderCompact;
        private UnityEngine.UIElements.Button documentPickerButton;
        private Label documentPickerName;
        private UnityEngine.UIElements.Button reviewButton;
        private Foldout diagnosticsFoldout;
        private Foldout operationsFoldout;
        private VisualElement diagnosticDetail;
        private VisualElement operationDetail;
        private VisualElement hierarchyHost;
        private ListView diagnosticList;
        private TreeView hierarchyList;
        private ListView operationList;
        private ToolbarSearchField operationSearchField;
        private UnityEngine.UIElements.Button buildGroupButton;
        private Toggle selectAllToggle;
        private List<UIWHierarchyEntry> hierarchyEntries;
        private Texture hierarchyGameObjectIcon;
        private VisualElement resultSummary;
        private HelpBox buildActionHelp;
        private VisualElement buildMessageActions;
        private UnityEngine.UIElements.Button copyBuildMessageButton;
        private UnityEngine.UIElements.Button copyAllDiagnosticsButton;
        private UnityEngine.UIElements.Button copySelectedDiagnosticButton;
        private Label readOnlyNote;
        private Label selectionSummary;
        private HelpBox selectionDependencyHelp;
        private UnityEngine.UIElements.Button buildSelectedButton;
        private bool diagnosticsBuilt;
        private bool hierarchyBuilt;
        private bool operationsBuilt;
        private UIWPreflightDiagnostic selectedDiagnostic;
        private UIWPlannedOperation selectedOperation;
        private UIWHierarchyEntry selectedHierarchyEntry;
        private List<UIWPlanRow> operationRows = new List<UIWPlanRow>();
        private readonly Dictionary<string, List<UIWPlannedOperation>> operationsByGroup = new Dictionary<string, List<UIWPlannedOperation>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<UIWPlannedOperation>> operationsByTarget = new Dictionary<string, List<UIWPlannedOperation>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<UIWPlannedOperation>> operationsByDependency = new Dictionary<string, List<UIWPlannedOperation>>(StringComparer.Ordinal);
        private readonly Dictionary<string, UIWPlannedOperation> operationsById = new Dictionary<string, UIWPlannedOperation>(StringComparer.Ordinal);
        private readonly Dictionary<string, UIWElement> documentElementsById = new Dictionary<string, UIWElement>(StringComparer.Ordinal);
        private readonly Dictionary<string, UIWHierarchyEntry> hierarchyEntriesById = new Dictionary<string, UIWHierarchyEntry>(StringComparer.Ordinal);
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
            selectedHierarchyEntry = null;
            selectedOperationIds.Clear();
            knownOperationIds.Clear();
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
            try
            {
                if (asset == null) return false;
                string assetPath = AssetDatabase.GetAssetPath(asset);
                return string.Equals(Path.GetExtension(assetPath), ".json", StringComparison.OrdinalIgnoreCase) &&
                       HasUIWFormatMarker(asset.text);
            }
            catch (Exception)
            {
                return false;
            }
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
            minSize = new Vector2(480f, 520f);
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
            rootVisualElement.RegisterCallback<GeometryChangedEvent>(evt => UpdateReviewHeaderHeight(evt.newRect.height));

            // Keep the workflow header and diagnostics in a bounded scroll area. The review workspace
            // sits beside it in the root layout so its split panes receive a real, finite height.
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

            readOnlyNote = new Label();
            readOnlyNote.style.fontSize = 12;
            readOnlyNote.style.opacity = 0.72f;
            readOnlyNote.style.marginBottom = 6;
            mainContentScroll.Add(readOnlyNote);

            sceneReferencesFoldout = new Foldout { text = "Scene References", value = true };
            sceneReferencesFoldout.style.display = DisplayStyle.None;
            mainContentScroll.Add(sceneReferencesFoldout);

            copyAllDiagnosticsButton = new UnityEngine.UIElements.Button(CopyAllDiagnostics) { text = "Copy all diagnostics" };
            copyAllDiagnosticsButton.SetEnabled(false);
            copyAllDiagnosticsButton.style.display = DisplayStyle.None;

            diagnosticsFoldout = new Foldout { text = "Issues and checks", value = false };
            diagnosticsFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureDiagnosticList();
            });
            mainContentScroll.Add(diagnosticsFoldout);

            operationsFoldout = new Foldout { text = "Review changes", value = false };
            operationsFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureOperationList();
            });
            operationsFoldout.style.flexGrow = 1;
            operationsFoldout.style.flexShrink = 1;
            operationsFoldout.style.minHeight = 0;
            operationsFoldout.style.minWidth = 0;
            operationsFoldout.style.display = DisplayStyle.None;
            rootVisualElement.Add(operationsFoldout);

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
            buildMessageActions = new VisualElement();
            buildMessageActions.style.flexDirection = FlexDirection.Row;
            buildMessageActions.style.justifyContent = Justify.FlexEnd;
            buildMessageActions.style.marginTop = 4;
            copyBuildMessageButton = new UnityEngine.UIElements.Button(CopyBuildMessage) { text = "Copy build log" };
            copyBuildMessageButton.tooltip = "Copy this UIWeaver status with document and Scene context.";
            buildMessageActions.style.display = DisplayStyle.None;
            buildMessageActions.Add(copyBuildMessageButton);
            buildFooter.Add(buildMessageActions);

            RebuildReport();
        }

        private void Analyze()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                string currentText = source == null ? null : source.text;
                if (!string.Equals(currentText, sceneReferenceDocumentText, StringComparison.Ordinal))
                {
                    sceneReferenceAssignments.Clear();
                    sceneReferenceDocumentText = currentText;
                }
                result = UIWPreflight.Analyze(source, scene, sceneReferenceAssignments);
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
            RefreshSceneReferenceControls();
            selectedDiagnostic = null;
            selectedOperation = null;
            selectedOperationIds.Clear();
            knownOperationIds.Clear();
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
            hierarchyList = null;
            hierarchyHost = null;
            hierarchyBuilt = false;
            selectedHierarchyEntry = null;
            diagnosticsBuilt = false;
            operationsBuilt = false;
            RebuildReport();
        }

        private void RefreshSceneReferenceControls()
        {
            if (sceneReferencesFoldout == null) return;
            sceneReferencesFoldout.contentContainer.Clear();
            UIWDocument document = result == null ? null : result.Document;
            UIWJsonValue references = document == null || document.schema4 == null ? null : document.schema4.Root.Get("sceneReferences");
            sceneReferencesFoldout.style.display = references == null || references.Items.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (references == null) return;
            for (int i = 0; i < references.Items.Count; i++)
            {
                UIWJsonValue reference = references.Items[i];
                string id = reference.Get("id").Scalar;
                string description = reference.Get("description").Scalar;
                string typeName = reference.Get("expectedType").Scalar;
                Type expectedType = string.IsNullOrWhiteSpace(typeName) ? typeof(UnityEngine.Object) : UIWBuildExecutorV4.ResolveUnityType(typeName);
                var field = new ObjectField(description)
                {
                    objectType = expectedType ?? typeof(UnityEngine.Object),
                    allowSceneObjects = true,
                    value = sceneReferenceAssignments.ContainsKey(id) ? sceneReferenceAssignments[id] : null
                };
                field.tooltip = string.IsNullOrWhiteSpace(typeName) ? "Assign a GameObject or Component from the target Scene." : "Assign a " + ShortTypeName(typeName) + " from the target Scene.";
                field.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue == null) sceneReferenceAssignments.Remove(id);
                    else sceneReferenceAssignments[id] = evt.newValue;
                    Analyze();
                });
                sceneReferencesFoldout.Add(field);
            }
        }

        private void RebuildReport()
        {
            if (resultSummary == null) return;
            if (readOnlyNote != null)
                readOnlyNote.text = result == null
                    ? "Analysis checks the document and open scene. It does not change the scene."
                    : "Target scene: " + SceneManager.GetActiveScene().name;
            if (result == null)
            {
                UpdateReviewHeaderHeight(rootVisualElement.resolvedStyle.height);
                if (reviewButton != null)
                {
                    reviewButton.text = "Proceed to Review";
                    reviewButton.SetEnabled(source != null);
                }
                if (buildSelectedButton != null) buildSelectedButton.style.display = DisplayStyle.None;
                if (buildActionHelp != null) buildActionHelp.style.display = DisplayStyle.None;
                if (buildMessageActions != null) buildMessageActions.style.display = DisplayStyle.None;
                diagnosticsFoldout.style.display = DisplayStyle.None;
                operationsFoldout.style.display = DisplayStyle.None;
                resultSummary.Clear();
                AddStatusPanel(source == null ? "CHOOSE A UI FILE" : "READY FOR REVIEW",
                    source == null ? "Select a JSON UI document above to begin." : source.name,
                    null, StatusTone.Neutral);
                copyAllDiagnosticsButton?.SetEnabled(false);
                if (copyAllDiagnosticsButton != null)
                {
                    copyAllDiagnosticsButton.text = "Copy all diagnostics";
                    copyAllDiagnosticsButton.style.display = DisplayStyle.None;
                }
                diagnosticsFoldout.text = "Issues and checks";
                operationsFoldout.text = "Review changes";
                diagnosticsFoldout.contentContainer.Clear();
                operationsFoldout.contentContainer.Clear();
                diagnosticsFoldout.value = false;
                operationsFoldout.value = false;
                diagnosticList = null;
                hierarchyList = null;
                hierarchyEntries = null;
                hierarchyHost = null;
                reviewSplitView = null;
                inspectorScroll = null;
                hierarchyPane = null;
                inspectorPane = null;
                reviewSplitInitialized = false;
                hierarchyBuilt = false;
                operationDetail = null;
                diagnosticsBuilt = false;
                operationsBuilt = false;
                return;
            }

            int errors = CountDiagnostics(UIWDiagnosticSeverity.Error);
            int warnings = CountDiagnostics(UIWDiagnosticSeverity.Warning);
            int infos = CountDiagnostics(UIWDiagnosticSeverity.Info);
            UpdateReviewHeaderHeight(rootVisualElement.resolvedStyle.height);
            if (reviewButton != null)
            {
                reviewButton.text = "Re-analyze";
                reviewButton.SetEnabled(source != null);
            }
            string state = result.HasErrors ? "FIX ISSUES FIRST" : "READY TO BUILD";
            if (buildSelectedButton != null) buildSelectedButton.style.display = DisplayStyle.Flex;
            operationsFoldout.style.display = DisplayStyle.Flex;
            if (buildActionHelp != null)
            {
                SetBuildActionStatus(result.HasErrors
                    ? "The UI cannot be built while errors remain. Select an issue above for its details."
                    : result.Operations.Count == 0
                        ? "No scene changes are needed for this document."
                        : "Only checked changes are added or updated. The scene is not saved automatically; use Unity Undo to reverse the build.", false);
                buildActionHelp.style.display = DisplayStyle.Flex;
            }
            string documentLabel = source == null ? "(no document)" : source.name;
            resultSummary.Clear();
            string[] counts =
            {
                errors + " errors",
                warnings + " warnings",
                infos + " notes"
            };
            AddStatusPanel(state, documentLabel, counts,
                result.HasErrors ? StatusTone.Error : StatusTone.Success);
            copyAllDiagnosticsButton?.SetEnabled(result.Diagnostics.Count > 0);
            if (copyAllDiagnosticsButton != null)
            {
                copyAllDiagnosticsButton.text = "Copy all diagnostics";
                copyAllDiagnosticsButton.style.display = result.Diagnostics.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            diagnosticsFoldout.text = result.HasErrors ? "Issues to fix" : "Warnings and notes";
            diagnosticsFoldout.style.display = result.Diagnostics.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            operationsFoldout.text = "Review changes";
            diagnosticsFoldout.contentContainer.Clear();
            operationsFoldout.contentContainer.Clear();
            diagnosticList = null;
            hierarchyList = null;
            hierarchyEntries = null;
            hierarchyHost = null;
            reviewSplitView = null;
            inspectorScroll = null;
            hierarchyPane = null;
            inspectorPane = null;
            reviewSplitInitialized = false;
            hierarchyBuilt = false;
            diagnosticsBuilt = false;
            operationsBuilt = false;
            operationsFoldout.value = true;
            EnsureOperationList();
            diagnosticsFoldout.value = errors > 0;
            if (diagnosticsFoldout.value) EnsureDiagnosticList();
        }

        private void UpdateReviewHeaderHeight(float windowHeight)
        {
            if (mainContentScroll == null) return;
            if (result == null)
            {
                mainContentScroll.style.flexGrow = 1;
                mainContentScroll.style.maxHeight = StyleKeyword.Auto;
                reviewHeaderCompact = null;
                return;
            }

            bool compact = windowHeight > 0 && windowHeight < 520;
            if (reviewHeaderCompact.HasValue && reviewHeaderCompact.Value == compact) return;
            reviewHeaderCompact = compact;
            mainContentScroll.style.flexGrow = 0;
            mainContentScroll.style.maxHeight = Length.Percent(compact ? 27 : 42);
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
            var diagnosticActions = new VisualElement();
            diagnosticActions.style.flexDirection = FlexDirection.Row;
            diagnosticActions.style.justifyContent = Justify.FlexEnd;
            diagnosticActions.style.marginTop = 4;
            diagnosticActions.Add(copyAllDiagnosticsButton);
            diagnosticsFoldout.Add(diagnosticActions);
            RenderDiagnosticDetail();
        }

        private VisualElement MakeDiagnosticRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 30;
            var summary = new Label { name = "summary" };
            summary.style.flexGrow = 1;
            summary.style.minWidth = 0;
            summary.style.whiteSpace = WhiteSpace.NoWrap;
            summary.style.textOverflow = TextOverflow.Ellipsis;
            summary.style.fontSize = 12;
            row.Add(summary);
            return row;
        }

        private void BindDiagnosticRow(VisualElement row, int index)
        {
            if (row == null || result == null || index < 0 || index >= result.Diagnostics.Count) return;
            UIWPreflightDiagnostic diagnostic = result.Diagnostics[index];
            if (diagnostic == null) return;
            row.userData = diagnostic;
            Label summary = row.Q<Label>("summary");
            if (summary != null)
            {
                summary.text = diagnostic.Severity + ": " + (diagnostic.Message ?? "No message provided.");
                summary.tooltip = diagnostic.Message ?? string.Empty;
            }
        }

        private void RenderDiagnosticDetail()
        {
            if (diagnosticDetail == null) return;
            diagnosticDetail.Clear();
            copySelectedDiagnosticButton = null;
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
            var detailActions = new VisualElement();
            detailActions.style.flexDirection = FlexDirection.Row;
            detailActions.style.justifyContent = Justify.FlexEnd;
            detailActions.style.marginTop = 4;
            copySelectedDiagnosticButton = new UnityEngine.UIElements.Button(CopySelectedDiagnostic) { text = "Copy issue" };
            copySelectedDiagnosticButton.tooltip = "Copy this diagnostic with its Unity, document, and location details.";
            detailActions.Add(copySelectedDiagnosticButton);
            diagnosticDetail.Add(detailActions);
        }

        private void EnsureHierarchyList()
        {
            if (hierarchyBuilt || operationsFoldout == null) return;
            hierarchyBuilt = true;
            hierarchyHost?.Clear();
            if (result == null || result.Document == null ||
                result.Document.canvas == null || result.Document.elements == null)
            {
                var unsupported = new Label("Fix the document issues above to view its UI hierarchy.");
                unsupported.style.whiteSpace = WhiteSpace.Normal;
                hierarchyHost?.Add(unsupported);
                return;
            }

            UIWDocument document = result.Document;
            if (string.IsNullOrWhiteSpace(document.canvas.id))
            {
                var invalidCanvas = new Label("The hierarchy preview is unavailable because the Canvas has no valid ID. Review the document issue above.");
                invalidCanvas.style.whiteSpace = WhiteSpace.Normal;
                hierarchyHost?.Add(invalidCanvas);
                return;
            }
            IndexOperations();
            hierarchyEntries = new List<UIWHierarchyEntry>(document.elements.Count + 1);
            UIWHierarchyEntry canvasEntry;
            UIWHierarchyEntry initialSelectionEntry;
            if (document.schemaVersion == 4)
            {
                string sceneRootId = "__uiw_scene_root__";
                while (FindSchema4Object(sceneRootId) != null) sceneRootId += "_";
                canvasEntry = new UIWHierarchyEntry
                {
                    Id = sceneRootId,
                    TreeId = 1,
                    DisplayName = "Scene",
                    IsSceneRoot = true,
                    ParentId = null
                };
                hierarchyEntries.Add(canvasEntry);
                initialSelectionEntry = canvasEntry;
                UIWJsonValue v4Objects = document.schema4.Root.Get("objects");
                for (int i = 0; i < v4Objects.Items.Count; i++)
                {
                    UIWJsonValue obj = v4Objects.Items[i];
                    string id = obj.Get("id").Scalar;
                    UIWJsonValue parent = obj.Get("parentId");
                    string parentId = parent.Kind == UIWJsonValue.ValueKind.Null ? sceneRootId : parent.Scalar;
                    var entry = new UIWHierarchyEntry
                    {
                        Id = id,
                        TreeId = hierarchyEntries.Count + 1,
                        DisplayName = obj.Get("name").Scalar,
                        IsCanvas = obj.Has("canvas"),
                        ParentId = parentId,
                        Element = FindDocumentElement(id)
                    };
                    AddTargetOperations(entry);
                    hierarchyEntries.Add(entry);
                    if (id == document.canvas.id) initialSelectionEntry = entry;
                }
            }
            else
            {
                canvasEntry = new UIWHierarchyEntry
                {
                    Id = document.canvas.id,
                    TreeId = 1,
                    DisplayName = string.IsNullOrWhiteSpace(document.canvas.name) ? "UIW_Canvas" : document.canvas.name,
                    IsCanvas = true,
                    ParentId = null
                };
                AddTargetOperations(canvasEntry);
                hierarchyEntries.Add(canvasEntry);
                for (int i = 0; i < document.elements.Count; i++)
                {
                    UIWElement element = document.elements[i];
                    if (element == null || string.IsNullOrWhiteSpace(element.id)) continue;
                    string parentId = string.IsNullOrEmpty(element.parentId) ? document.canvas.id : element.parentId;
                    var entry = new UIWHierarchyEntry
                    {
                        Id = element.id,
                        TreeId = hierarchyEntries.Count + 1,
                        DisplayName = ElementName(element),
                        ParentId = parentId,
                        Element = element
                    };
                    AddTargetOperations(entry);
                    hierarchyEntries.Add(entry);
                }
                initialSelectionEntry = canvasEntry;
            }

            var entriesById = new Dictionary<string, UIWHierarchyEntry>(StringComparer.Ordinal);
            for (int i = 0; i < hierarchyEntries.Count; i++)
                if (!string.IsNullOrWhiteSpace(hierarchyEntries[i].Id)) entriesById[hierarchyEntries[i].Id] = hierarchyEntries[i];
            for (int i = 0; document.schemaVersion != 4 && i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                if (element == null || string.IsNullOrWhiteSpace(element.id) || element.type != "Button") continue;
                UIWHierarchyEntry buttonEntry;
                if (!entriesById.TryGetValue(element.id, out buttonEntry)) continue;
                UIWPlannedOperation generatedBy = null;
                for (int o = 0; o < buttonEntry.TargetOperations.Count; o++)
                    if (buttonEntry.TargetOperations[o].Id.StartsWith("element:", StringComparison.Ordinal)) { generatedBy = buttonEntry.TargetOperations[o]; break; }
                string generatedId = "__uiw_generated_label__" + element.id;
                while (entriesById.ContainsKey(generatedId)) generatedId += "_";
                var labelEntry = new UIWHierarchyEntry
                {
                    Id = generatedId,
                    ParentId = element.id,
                    TreeId = hierarchyEntries.Count + 1,
                    DisplayName = "Label",
                    IsGenerated = true,
                    BackingOperation = generatedBy
                };
                buttonEntry.Children.Add(labelEntry);
                hierarchyEntries.Add(labelEntry);
                entriesById[labelEntry.Id] = labelEntry;
            }
            for (int i = 0; i < hierarchyEntries.Count; i++)
            {
                UIWHierarchyEntry entry = hierarchyEntries[i];
                if (entry.IsGenerated || entry.IsSceneRoot) continue;
                if (string.IsNullOrEmpty(entry.ParentId)) continue;
                UIWHierarchyEntry parent;
                if (entriesById.TryGetValue(entry.ParentId, out parent)) parent.Children.Add(entry);
            }
            hierarchyEntriesById.Clear();
            for (int i = 0; i < hierarchyEntries.Count; i++)
                if (!string.IsNullOrWhiteSpace(hierarchyEntries[i].Id)) hierarchyEntriesById[hierarchyEntries[i].Id] = hierarchyEntries[i];

            string query = operationSearchQuery ?? string.Empty;
            var visibleTreeIds = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(query))
            {
                for (int i = 0; i < hierarchyEntries.Count; i++) visibleTreeIds.Add(hierarchyEntries[i].TreeId);
            }
            else
            {
                for (int i = 0; i < hierarchyEntries.Count; i++)
                {
                    UIWHierarchyEntry entry = hierarchyEntries[i];
                    if (!MatchesHierarchyEntry(entry, query)) continue;
                    UIWHierarchyEntry current = entry;
                    while (current != null && visibleTreeIds.Add(current.TreeId))
                    {
                        if (string.IsNullOrEmpty(current.ParentId)) break;
                        entriesById.TryGetValue(current.ParentId, out current);
                    }
                }
                if (visibleTreeIds.Count == 0)
                {
                    selectedHierarchyEntry = null;
                    selectedOperation = null;
                    var empty = new Label("No UI objects match this search.");
                    empty.style.opacity = 0.75f;
                    hierarchyHost?.Add(empty);
                    RenderOperationDetail();
                    return;
                }
            }

            var traversal = new Stack<UIWHierarchyEntry>();
            var postOrder = new Stack<UIWHierarchyEntry>();
            traversal.Push(canvasEntry);
            while (traversal.Count > 0)
            {
                UIWHierarchyEntry current = traversal.Pop();
                if (!visibleTreeIds.Contains(current.TreeId)) continue;
                postOrder.Push(current);
                for (int i = current.Children.Count - 1; i >= 0; i--)
                    if (visibleTreeIds.Contains(current.Children[i].TreeId)) traversal.Push(current.Children[i]);
            }

            var treeItemsById = new Dictionary<int, TreeViewItemData<UIWHierarchyEntry>>(hierarchyEntries.Count);
            while (postOrder.Count > 0)
            {
                UIWHierarchyEntry entry = postOrder.Pop();
                var childItems = new List<TreeViewItemData<UIWHierarchyEntry>>(entry.Children.Count);
                for (int i = 0; i < entry.Children.Count; i++)
                {
                    if (!visibleTreeIds.Contains(entry.Children[i].TreeId)) continue;
                    TreeViewItemData<UIWHierarchyEntry> childItem;
                    if (treeItemsById.TryGetValue(entry.Children[i].TreeId, out childItem))
                        childItems.Add(childItem);
                }
                treeItemsById[entry.TreeId] = new TreeViewItemData<UIWHierarchyEntry>(entry.TreeId, entry, childItems);
            }

            TreeViewItemData<UIWHierarchyEntry> rootItem = treeItemsById[canvasEntry.TreeId];
            RecalculateHierarchySelectionStates();
            hierarchyList = new TreeView(24, MakeHierarchyRow, BindHierarchyRow)
            {
                selectionType = SelectionType.Single,
                horizontalScrollingEnabled = false,
            };
            hierarchyList.style.minWidth = 0;
            hierarchyList.style.minHeight = 0;
            hierarchyList.style.flexGrow = 1;
            hierarchyList.style.flexShrink = 1;
            hierarchyList.SetRootItems(new List<TreeViewItemData<UIWHierarchyEntry>> { rootItem });
            hierarchyList.ExpandItem(canvasEntry.TreeId);
            if (!string.IsNullOrWhiteSpace(query)) hierarchyList.ExpandAll();
            hierarchyList.selectionChanged += SelectHierarchyEntry;
            hierarchyHost?.Add(hierarchyList);
            if (selectedHierarchyEntry == null || !visibleTreeIds.Contains(selectedHierarchyEntry.TreeId))
            {
                selectedHierarchyEntry = initialSelectionEntry;
                selectedOperation = GetPrimaryOperation(initialSelectionEntry);
            }
            hierarchyList.SetSelectionById(selectedHierarchyEntry.TreeId);
            RenderOperationDetail();
        }

        private static bool MatchesHierarchyEntry(UIWHierarchyEntry entry, string query)
        {
            if (entry == null) return false;
            query = query ?? string.Empty;
            if ((entry.DisplayName ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            for (int i = 0; i < entry.TargetOperations.Count; i++)
            {
                UIWPlannedOperation operation = entry.TargetOperations[i];
                if (operation != null &&
                    ((operation.DisplayLabel ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     (operation.DisplaySummary ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            }
            return false;
        }

        private void IndexOperations()
        {
            operationsByGroup.Clear();
            operationsByTarget.Clear();
            operationsByDependency.Clear();
            operationsById.Clear();
            if (result == null) return;
            for (int i = 0; i < result.Operations.Count; i++)
            {
                UIWPlannedOperation operation = result.Operations[i];
                if (operation == null) continue;
                if (!string.IsNullOrEmpty(operation.Id)) operationsById[operation.Id] = operation;
                for (int d = 0; d < operation.DependsOn.Count; d++)
                {
                    string dependencyId = operation.DependsOn[d];
                    if (string.IsNullOrEmpty(dependencyId)) continue;
                    List<UIWPlannedOperation> dependents;
                    if (!operationsByDependency.TryGetValue(dependencyId, out dependents))
                    {
                        dependents = new List<UIWPlannedOperation>();
                        operationsByDependency.Add(dependencyId, dependents);
                    }
                    dependents.Add(operation);
                }
                if (string.IsNullOrEmpty(operation.TargetId)) continue;
                List<UIWPlannedOperation> targetOperations;
                if (!operationsByTarget.TryGetValue(operation.TargetId, out targetOperations))
                {
                    targetOperations = new List<UIWPlannedOperation>();
                    operationsByTarget.Add(operation.TargetId, targetOperations);
                }
                targetOperations.Add(operation);
                if (string.IsNullOrWhiteSpace(operation.SelectionGroupKey)) continue;
                List<UIWPlannedOperation> group;
                if (!operationsByGroup.TryGetValue(operation.SelectionGroupKey, out group))
                {
                    group = new List<UIWPlannedOperation>();
                    operationsByGroup.Add(operation.SelectionGroupKey, group);
                }
                group.Add(operation);
            }
        }

        private void AddTargetOperations(UIWHierarchyEntry entry)
        {
            if (entry == null || result == null) return;
            List<UIWPlannedOperation> operations;
            if (operationsByTarget.TryGetValue(entry.Id, out operations)) entry.TargetOperations.AddRange(operations);
        }

        private void RecalculateHierarchySelectionStates()
        {
            if (hierarchyEntries == null || hierarchyEntries.Count == 0) return;
            var traversal = new Stack<UIWHierarchyEntry>();
            var postOrder = new List<UIWHierarchyEntry>(hierarchyEntries.Count);
            traversal.Push(hierarchyEntries[0]);
            while (traversal.Count > 0)
            {
                UIWHierarchyEntry entry = traversal.Pop();
                postOrder.Add(entry);
                entry.OperationCount = entry.TargetOperations.Count;
                entry.SelectedOperationCount = 0;
                for (int i = 0; i < entry.TargetOperations.Count; i++)
                    if (selectedOperationIds.Contains(entry.TargetOperations[i].Id)) entry.SelectedOperationCount++;
                for (int i = 0; i < entry.Children.Count; i++) traversal.Push(entry.Children[i]);
            }
            for (int i = postOrder.Count - 1; i >= 0; i--)
            {
                UIWHierarchyEntry entry = postOrder[i];
                if (entry.IsGenerated || string.IsNullOrEmpty(entry.ParentId)) continue;
                UIWHierarchyEntry parent;
                if (!hierarchyEntriesById.TryGetValue(entry.ParentId, out parent)) continue;
                parent.OperationCount += entry.OperationCount;
                parent.SelectedOperationCount += entry.SelectedOperationCount;
            }
        }

        private void SetHierarchySubtreeSelected(UIWHierarchyEntry root, bool selected)
        {
            if (root == null) return;
            var pending = new Stack<UIWHierarchyEntry>();
            var operations = new List<UIWPlannedOperation>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                UIWHierarchyEntry entry = pending.Pop();
                operations.AddRange(entry.TargetOperations);
                for (int i = 0; i < entry.Children.Count; i++) pending.Push(entry.Children[i]);
            }
            SetOperationsSelected(operations, selected);
        }

        private void SelectHierarchyEntry(IEnumerable<object> selected)
        {
            selectedHierarchyEntry = null;
            foreach (object item in selected)
            {
                selectedHierarchyEntry = item as UIWHierarchyEntry;
                break;
            }
            selectedOperation = GetPrimaryOperation(selectedHierarchyEntry);
            RenderOperationDetail();
        }

        private static UIWPlannedOperation GetPrimaryOperation(UIWHierarchyEntry entry)
        {
            if (entry == null) return null;
            if (entry.BackingOperation != null) return entry.BackingOperation;
            string preferredPrefix = entry.IsCanvas ? "canvas:" : "element:";
            for (int i = 0; i < entry.TargetOperations.Count; i++)
                if (entry.TargetOperations[i].Id.StartsWith(preferredPrefix, StringComparison.Ordinal)) return entry.TargetOperations[i];
            return entry.TargetOperations.Count > 0 ? entry.TargetOperations[0] : null;
        }

        private VisualElement MakeHierarchyRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minWidth = 0;
            row.style.height = 24;
            var include = new Toggle { name = "include" };
            include.style.marginLeft = 0;
            include.style.marginRight = 3;
            include.RegisterValueChangedCallback(evt =>
            {
                UIWHierarchyEntry entry = row.userData as UIWHierarchyEntry;
                if (entry == null) return;
                SetHierarchySubtreeSelected(entry, evt.newValue);
                UpdateSelectionReview();
            });
            row.Add(include);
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
            var state = new Label { name = "hierarchy-state" };
            state.style.fontSize = 10;
            state.style.opacity = 0.74f;
            state.style.marginLeft = 5;
            state.style.marginRight = 5;
            row.Add(state);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (IsInsideControl(evt.target as VisualElement, row)) return;
                UIWHierarchyEntry entry = row.userData as UIWHierarchyEntry;
                if (entry != null && hierarchyList != null) hierarchyList.SetSelectionById(entry.TreeId);
            });
            return row;
        }

        private void BindHierarchyRow(VisualElement row, int index)
        {
            if (row == null || hierarchyList == null) return;
            UIWHierarchyEntry entry = hierarchyList.GetItemDataForIndex<UIWHierarchyEntry>(index);
            row.userData = entry;
            Label label = row.Q<Label>("hierarchy-label");
            Image icon = row.Q<Image>("hierarchy-icon");
            Toggle include = row.Q<Toggle>("include");
            Label state = row.Q<Label>("hierarchy-state");
            if (hierarchyGameObjectIcon == null)
                hierarchyGameObjectIcon = EditorGUIUtility.ObjectContent(null, typeof(GameObject)).image;
            if (icon != null)
            {
                icon.image = entry != null && entry.IsSceneRoot
                    ? EditorGUIUtility.IconContent("SceneAsset Icon").image
                    : entry != null && entry.IsCanvas
                        ? GetInspectorTypeIcon(typeof(Canvas))
                        : hierarchyGameObjectIcon;
                icon.tintColor = EditorGUIUtility.isProSkin
                    ? Color.white
                    : new Color(0.62f, 0.62f, 0.62f, 1f);
            }
            if (label != null) label.text = entry == null ? string.Empty : entry.DisplayName ?? "(unnamed)";
            int selected = entry == null ? 0 : entry.SelectedOperationCount;
            UIWPlannedOperation primary = GetPrimaryOperation(entry);
            bool generatedIncluded = entry != null && entry.IsGenerated && entry.BackingOperation != null && selectedOperationIds.Contains(entry.BackingOperation.Id);
            if (include != null)
            {
                include.SetValueWithoutNotify(generatedIncluded || entry != null && entry.OperationCount > 0 && selected == entry.OperationCount);
                include.showMixedValue = selected > 0 && entry != null && selected < entry.OperationCount;
                include.SetEnabled(entry != null && entry.OperationCount > 0 && !entry.IsGenerated && result != null && !result.HasErrors);
                include.tooltip = entry == null ? string.Empty : entry.IsGenerated
                    ? "This helper object is generated as part of its Button."
                    : "Include the planned changes for " + (entry.DisplayName ?? "this object") + ".";
            }
            if (state != null)
            {
                state.text = entry != null && entry.IsGenerated ? "GENERATED" : primary == null || string.IsNullOrEmpty(primary.Kind) ? string.Empty : primary.Kind.ToUpperInvariant();
                state.tooltip = primary == null ? string.Empty : primary.DisplaySummary ?? string.Empty;
                StatusTone? actionTone = entry == null || entry.IsGenerated ? (StatusTone?)null : GetOperationActionTone(primary);
                state.style.color = StyleKeyword.Null;
                state.style.unityFontStyleAndWeight = FontStyle.Normal;
                state.style.opacity = actionTone.HasValue ? 1f : 0.74f;
                if (actionTone.HasValue)
                {
                    Color accent;
                    GetStatusColors(actionTone.Value, out accent, out _);
                    state.style.color = accent;
                    state.style.unityFontStyleAndWeight = FontStyle.Bold;
                }
            }
            if (icon != null)
            {
                icon.image = entry != null && entry.IsCanvas
                    ? GetInspectorTypeIcon(typeof(UnityEngine.Canvas))
                    : hierarchyGameObjectIcon;
                icon.tintColor = EditorGUIUtility.isProSkin
                    ? Color.white
                    : new Color(0.62f, 0.62f, 0.62f, 1f);
            }
        }

        private void EnsureOperationList()
        {
            if (operationsBuilt || result == null) return;
            operationsBuilt = true;
            IndexOperations();
            operationsFoldout.contentContainer.style.flexDirection = FlexDirection.Column;
            operationsFoldout.contentContainer.style.flexGrow = 1;
            operationsFoldout.contentContainer.style.flexShrink = 1;
            operationsFoldout.contentContainer.style.minHeight = 0;
            operationsFoldout.contentContainer.style.minWidth = 0;
            var selectionBar = new Toolbar();
            selectionBar.style.marginBottom = 4;
            selectAllToggle = new Toggle("Include all changes");
            selectAllToggle.tooltip = "Include every planned change. Clear the toggle to omit all changes; a mixed mark means only some are included.";
            selectAllToggle.SetEnabled(!result.HasErrors);
            selectAllToggle.RegisterValueChangedCallback(evt =>
            {
                SetAllOperationsSelected(evt.newValue);
            });
            selectionBar.Add(selectAllToggle);
            buildGroupButton = CreateBuildGroupButton();
            buildGroupButton.style.marginLeft = 6;
            buildGroupButton.style.flexShrink = 0;
            selectionBar.Add(buildGroupButton);
            operationsFoldout.Add(selectionBar);

            hierarchyPane = new VisualElement();
            hierarchyPane.style.flexDirection = FlexDirection.Column;
            hierarchyPane.style.minWidth = 0;
            hierarchyPane.style.minHeight = 0;
            hierarchyPane.style.flexShrink = 1;

            var hierarchyTitleRow = new VisualElement();
            hierarchyTitleRow.style.flexDirection = FlexDirection.Row;
            hierarchyTitleRow.style.alignItems = Align.Center;
            hierarchyTitleRow.style.minWidth = 0;
            hierarchyTitleRow.style.marginBottom = 3;
            var hierarchyHeading = new Label("UI Hierarchy");
            hierarchyHeading.style.unityFontStyleAndWeight = FontStyle.Bold;
            hierarchyHeading.style.flexShrink = 0;
            hierarchyTitleRow.Add(hierarchyHeading);
            var hierarchyTitleSpacer = new VisualElement();
            hierarchyTitleSpacer.style.flexGrow = 1;
            hierarchyTitleRow.Add(hierarchyTitleSpacer);
            selectionSummary = new Label("0 / 0");
            selectionSummary.tooltip = "Selected planned changes / total planned changes.";
            selectionSummary.style.fontSize = 11;
            selectionSummary.style.opacity = 0.72f;
            selectionSummary.style.flexShrink = 0;
            selectionSummary.style.unityTextAlign = TextAnchor.MiddleRight;
            hierarchyTitleRow.Add(selectionSummary);
            hierarchyPane.Add(hierarchyTitleRow);

            var toolbar = new Toolbar();
            toolbar.style.flexShrink = 0;
            operationSearchField = new ToolbarSearchField();
            operationSearchField.style.flexGrow = 1;
            operationSearchField.RegisterValueChangedCallback(evt => RebuildHierarchyFilter(evt.newValue));
            toolbar.Add(operationSearchField);
            hierarchyPane.Add(toolbar);

            hierarchyHost = new VisualElement();
            hierarchyHost.style.flexGrow = 1;
            hierarchyHost.style.flexShrink = 1;
            hierarchyHost.style.minHeight = 0;
            hierarchyHost.style.minWidth = 0;
            hierarchyPane.Add(hierarchyHost);

            inspectorPane = new VisualElement();
            inspectorPane.style.flexDirection = FlexDirection.Column;
            inspectorPane.style.minWidth = 0;
            inspectorPane.style.minHeight = 0;
            inspectorPane.style.flexGrow = 1;
            inspectorPane.style.flexShrink = 1;
            var inspectorTitleRow = new VisualElement();
            inspectorTitleRow.style.flexDirection = FlexDirection.Row;
            inspectorTitleRow.style.alignItems = Align.Center;
            inspectorTitleRow.style.marginBottom = 3;
            string inspectorIconName = EditorGUIUtility.isProSkin ? "d_UnityEditor.InspectorWindow" : "UnityEditor.InspectorWindow";
            Texture inspectorIconTexture = EditorGUIUtility.IconContent(inspectorIconName).image;
            if (inspectorIconTexture == null)
                inspectorIconTexture = EditorGUIUtility.IconContent(EditorGUIUtility.isProSkin
                    ? "UnityEditor.InspectorWindow"
                    : "d_UnityEditor.InspectorWindow").image;
            var inspectorIcon = new Image { image = inspectorIconTexture, tooltip = "Inspector" };
            inspectorIcon.style.width = 16;
            inspectorIcon.style.height = 16;
            inspectorIcon.style.marginRight = 4;
            inspectorIcon.pickingMode = PickingMode.Ignore;
            inspectorTitleRow.Add(inspectorIcon);
            var inspectorHeading = new Label("Inspector");
            inspectorHeading.style.unityFontStyleAndWeight = FontStyle.Bold;
            inspectorTitleRow.Add(inspectorHeading);
            var inspectorTitleSpacer = new VisualElement();
            inspectorTitleSpacer.style.flexGrow = 1;
            inspectorTitleRow.Add(inspectorTitleSpacer);
            var readOnlyStatus = new Label("Read only");
            readOnlyStatus.style.fontSize = 10;
            readOnlyStatus.style.opacity = 0.68f;
            readOnlyStatus.style.flexShrink = 0;
            readOnlyStatus.style.unityTextAlign = TextAnchor.MiddleRight;
            inspectorTitleRow.Add(readOnlyStatus);
            inspectorPane.Add(inspectorTitleRow);

            inspectorScroll = new ScrollView(ScrollViewMode.Vertical);
            inspectorScroll.style.flexGrow = 1;
            inspectorScroll.style.flexShrink = 1;
            inspectorScroll.style.minHeight = 0;
            inspectorScroll.style.minWidth = 0;
            inspectorScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            inspectorScroll.contentContainer.style.minWidth = 0;
            inspectorScroll.contentContainer.style.width = Length.Percent(100);
            inspectorPane.Add(inspectorScroll);

            selectionDependencyHelp = new HelpBox(string.Empty, HelpBoxMessageType.Warning);
            selectionDependencyHelp.style.display = DisplayStyle.None;
            operationsFoldout.Add(selectionDependencyHelp);
            selectionDependencyHelp.style.flexShrink = 0;

            operationDetail = new VisualElement();
            operationDetail.style.flexDirection = FlexDirection.Column;
            operationDetail.style.alignItems = Align.Stretch;
            operationDetail.style.flexGrow = 0;
            operationDetail.style.flexShrink = 0;
            operationDetail.style.flexBasis = StyleKeyword.Auto;
            operationDetail.style.height = StyleKeyword.Auto;
            operationDetail.style.minWidth = 0;
            operationDetail.style.width = Length.Percent(100);
            inspectorScroll.Add(operationDetail);
            bool initiallyStacked = operationsFoldout.resolvedStyle.width > 0 && operationsFoldout.resolvedStyle.width < 760;
            BuildReviewSplit(initiallyStacked);
            EnsureHierarchyList();
            RenderOperationDetail();
            UpdateSelectionReview();
        }

        private void BuildReviewSplit(bool stacked)
        {
            if (reviewSplitInitialized && reviewSplitStacked == stacked) return;
            reviewSplitStacked = stacked;
            reviewSplitInitialized = true;
            if (reviewSplitView != null) reviewSplitView.RemoveFromHierarchy();
            hierarchyPane.RemoveFromHierarchy();
            inspectorPane.RemoveFromHierarchy();

            // The fixed pane uses a minimum only. No maximum is set, so users can drag it wider/taller.
            // TwoPaneSplitView controls the fixed pane dimension; only its flexible pane gets flex-grow.
            hierarchyPane.style.minWidth = stacked ? 0 : 260;
            hierarchyPane.style.minHeight = stacked ? 140 : 0;
            hierarchyPane.style.flexGrow = 0;
            inspectorPane.style.minWidth = stacked ? 0 : 280;
            inspectorPane.style.minHeight = stacked ? 140 : 0;
            inspectorPane.style.flexGrow = 1;

            reviewSplitView = new TwoPaneSplitView(
                0,
                stacked ? 200 : 340,
                stacked ? TwoPaneSplitViewOrientation.Vertical : TwoPaneSplitViewOrientation.Horizontal)
            {
                viewDataKey = stacked
                    ? "UIWeaver.DocumentBuilder.ReviewSplit.Stacked"
                    : "UIWeaver.DocumentBuilder.ReviewSplit.SideBySide"
            };
            reviewSplitView.style.flexGrow = 1;
            reviewSplitView.style.flexShrink = 1;
            reviewSplitView.style.minHeight = stacked ? 280 : 0;
            reviewSplitView.style.minWidth = 0;
            reviewSplitView.Add(hierarchyPane);
            reviewSplitView.Add(inspectorPane);
            reviewSplitView.RegisterCallback<GeometryChangedEvent>(OnReviewSplitGeometryChanged);
            operationsFoldout.contentContainer.Add(reviewSplitView);
        }

        private void OnReviewSplitGeometryChanged(GeometryChangedEvent evt)
        {
            if (reviewSplitView == null) return;
            float width = evt.newRect.width;
            // Hysteresis keeps the layout from switching repeatedly near the breakpoint while resizing.
            if (!reviewSplitStacked && width < 800)
                BuildReviewSplit(true);
            else if (reviewSplitStacked && width > 840)
                BuildReviewSplit(false);
        }

        private UnityEngine.UIElements.Button CreateBuildGroupButton()
        {
            var menu = new UnityEngine.UIElements.Button { text = operationsByGroup.Count == 0 ? "No groups" : "Select group  ▾" };
            menu.tooltip = "Select or clear all planned changes in a named document group.";
            if (operationsByGroup.Count == 0)
            {
                menu.SetEnabled(false);
                menu.tooltip = "This document has no named build groups.";
                return menu;
            }
            menu.SetEnabled(!result.HasErrors);
            menu.clicked += () =>
            {
                var dropdown = new GenericDropdownMenu();
                foreach (KeyValuePair<string, List<UIWPlannedOperation>> pair in operationsByGroup)
                {
                    string key = pair.Key;
                    string label = pair.Value.Count > 0 ? pair.Value[0].SelectionGroupLabel : key;
                    int selectedCount = 0;
                    for (int i = 0; i < pair.Value.Count; i++)
                        if (selectedOperationIds.Contains(pair.Value[i].Id)) selectedCount++;
                    bool isSelected = pair.Value.Count > 0 && selectedCount == pair.Value.Count;
                    dropdown.AddItem(label, isSelected, _ =>
                    {
                        List<UIWPlannedOperation> group;
                        if (!operationsByGroup.TryGetValue(key, out group)) return;
                        int currentSelectedCount = 0;
                        for (int i = 0; i < group.Count; i++)
                            if (selectedOperationIds.Contains(group[i].Id)) currentSelectedCount++;
                        SetBuildGroupSelected(key, currentSelectedCount != group.Count);
                        hierarchyList?.Rebuild();
                        UpdateSelectionReview();
                    }, null);
                }
                dropdown.DropDown(menu.worldBound, rootVisualElement, DropdownMenuSizeMode.Auto);
            };
            return menu;
        }

        private void RebuildHierarchyFilter(string query)
        {
            operationSearchQuery = query ?? string.Empty;
            hierarchyBuilt = false;
            hierarchyList = null;
            hierarchyEntries = null;
            hierarchyHost?.Clear();
            EnsureHierarchyList();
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
            SetOperationsSelected(group, selected);
        }

        private void BuildSelected()
        {
            if (source == null || result == null || result.HasErrors || selectedOperationIds.Count == 0 || UIWBuildProgressWindow.IsRunning)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SetBuildActionStatus("Exit Play Mode before building so the scene changes can be recorded and undone.", true);
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            var reviewedSelection = new HashSet<string>(selectedOperationIds, StringComparer.Ordinal);
            UIWPreflightResult refreshed;
            try
            {
                refreshed = UIWPreflight.Analyze(source, scene, sceneReferenceAssignments);
            }
            catch (Exception exception)
            {
                if (buildActionHelp != null)
                    SetBuildActionStatus("UIWeaver could not re-check the document before building (" + exception.GetType().Name + "). Analyze again and review the reported issue.", true);
                return;
            }
            bool stale = source.text != analyzedDocumentText || scene.path != analyzedScenePath ||
                scene.handle != analyzedSceneHandle || !PlansMatch(result, refreshed);
            if (stale)
            {
                Analyze();
                selectedOperationIds.IntersectWith(reviewedSelection);
                operationList?.Rebuild();
                UpdateSelectionReview();
                SetBuildActionStatus("The document or target scene changed since analysis. The plan was refreshed; review the changes and click Build again.", true);
                return;
            }

            if (refreshed.HasErrors)
            {
                Analyze();
                SetBuildActionStatus("The refreshed plan has errors. Resolve them before building.", true);
                return;
            }

            var selection = new HashSet<string>(selectedOperationIds, StringComparer.Ordinal);
            if (!IsSelectionValid(refreshed, selection, out string selectionError))
            {
                SetBuildActionStatus(selectionError, true);
                UpdateSelectionReview();
                return;
            }
            List<UIWBuildStep> steps;
            string error;
            bool stepsCreated;
            try { stepsCreated = UIWBuildExecutor.TryCreateSteps(refreshed.Document, scene, selection, sceneReferenceAssignments, out steps, out error); }
            catch (Exception exception)
            {
                if (buildActionHelp != null)
                    SetBuildActionStatus("UIWeaver could not prepare these scene changes (" + exception.GetType().Name + "). No scene changes were applied.", true);
                return;
            }
            if (!stepsCreated)
            {
                SetBuildActionStatus(error, true);
                return;
            }

            buildSelectedButton.SetEnabled(false);
            SetBuildActionStatus("Building the reviewed selection. You can cancel; cancellation rolls back this build.", false);
            rootVisualElement.SetEnabled(false);
            UIWBuildProgressWindow.StartBuild(steps, scene, AssetDatabase.GetAssetPath(source), (success, message) =>
            {
                if (rootVisualElement != null) rootVisualElement.SetEnabled(true);
                UpdateSelectionReview();
                SetBuildActionStatus(message, true);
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
                if (a == null || b == null)
                {
                    if (!ReferenceEquals(a, b)) return false;
                    continue;
                }
                if (a.Code != b.Code || a.Location != b.Location || a.Message != b.Message || a.Severity != b.Severity) return false;
            }
            for (int i = 0; i < left.Operations.Count; i++)
            {
                UIWPlannedOperation a = left.Operations[i];
                UIWPlannedOperation b = right.Operations[i];
                if (a == null || b == null)
                {
                    if (!ReferenceEquals(a, b)) return false;
                    continue;
                }
                if (a.Id != b.Id || a.Kind != b.Kind || a.Summary != b.Summary || a.DependsOn.Count != b.DependsOn.Count) return false;
                for (int d = 0; d < a.DependsOn.Count; d++)
                    if (a.DependsOn[d] != b.DependsOn[d]) return false;
            }
            return true;
        }

        private static bool IsSelectionValid(UIWPreflightResult plan, HashSet<string> selection, out string error)
        {
            error = null;
            if (plan == null || selection == null)
            {
                error = "The reviewed plan is no longer available. Analyze the document again before building.";
                return false;
            }
            var known = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.Operations.Count; i++)
                if (plan.Operations[i] != null && !string.IsNullOrEmpty(plan.Operations[i].Id)) known.Add(plan.Operations[i].Id);
            foreach (string selectedId in selection)
                if (!known.Contains(selectedId))
                {
                    error = "The selection no longer matches the analyzed plan. Analyze again and review the refreshed changes.";
                    return false;
                }
            for (int i = 0; i < plan.Operations.Count; i++)
            {
                UIWPlannedOperation operation = plan.Operations[i];
                if (operation == null || string.IsNullOrEmpty(operation.Id)) continue;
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
                SetOperationsSelected(result.Operations, true);
            UpdateSelectionReview();
        }

        private void SetOperationSelected(UIWPlannedOperation operation, bool selected)
        {
            if (operation == null) return;
            var pending = new Queue<UIWPlannedOperation>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            pending.Enqueue(operation);
            ApplyOperationSelection(pending, visited, selected);
        }

        private void SetOperationsSelected(IList<UIWPlannedOperation> operations, bool selected)
        {
            if (operations == null || operations.Count == 0) return;
            var pending = new Queue<UIWPlannedOperation>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < operations.Count; i++)
                if (operations[i] != null) pending.Enqueue(operations[i]);
            ApplyOperationSelection(pending, visited, selected);
        }

        private void ApplyOperationSelection(Queue<UIWPlannedOperation> pending, HashSet<string> visited, bool selected)
        {
            while (pending.Count > 0)
            {
                UIWPlannedOperation current = pending.Dequeue();
                if (current == null || string.IsNullOrEmpty(current.Id) || !visited.Add(current.Id)) continue;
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
                    List<UIWPlannedOperation> dependents;
                    if (operationsByDependency.TryGetValue(current.Id, out dependents))
                        for (int i = 0; i < dependents.Count; i++) pending.Enqueue(dependents[i]);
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
            List<UIWPlannedOperation> dependents;
            if (operationsByDependency.TryGetValue(dependency.Id, out dependents))
                for (int i = 0; i < dependents.Count; i++)
                    if (selectedOperationIds.Contains(dependents[i].Id)) return true;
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
            selectionSummary.text = selectedCount + " / " + total;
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
                SetBuildActionStatus(conflictCount > 0
                    ? "Include the required scene changes shown above before building."
                    : "Only checked changes will be applied. The scene will stay unsaved until you save it; use Unity Undo to reverse this build.", conflictCount > 0);
            }
            RecalculateHierarchySelectionStates();
            hierarchyList?.Rebuild();
            RenderOperationDetail();
        }

        private void RenderOperationDetail()
        {
            if (operationDetail == null) return;
            operationDetail.Clear();
            if (selectedOperation == null)
            {
                var hint = new Label("Select a GameObject in the hierarchy to preview its planned setup.");
                hint.style.opacity = 0.72f;
                hint.style.whiteSpace = WhiteSpace.Normal;
                operationDetail.Add(hint);
                return;
            }

            bool isElementOperation = selectedOperation.Id.StartsWith("element:", StringComparison.Ordinal);
            bool isConfiguredComponent = selectedOperation.Id.StartsWith("configured:", StringComparison.Ordinal);
            bool isSchema4Component = selectedOperation.Id.StartsWith("v4-component:", StringComparison.Ordinal);
            bool isSchema4Event = selectedOperation.Id.StartsWith("v4-event:", StringComparison.Ordinal);
            UIWElement targetElement = FindDocumentElement(selectedOperation.TargetId);
            string targetName = targetElement == null ? GetTargetName(selectedOperation) : ElementName(targetElement);
            AddInspectorComponentHeader(targetName, typeof(GameObject));
            AddInspectorRow("Change", GetFriendlyOperationAction(selectedOperation));

            if (isElementOperation && targetElement != null)
            {
                UIWJsonValue schema4Object = FindSchema4Object(selectedOperation.TargetId);
                AddInspectorComponentHeader("Rect Transform", typeof(RectTransform));
                if (schema4Object != null)
                    AddSchema4ObjectPreview(schema4Object);
                else
                {
                    string parentName = string.IsNullOrEmpty(targetElement.parentId)
                        ? "UIW_Canvas"
                        : GetDocumentObjectName(targetElement.parentId);
                    AddInspectorRow("Parent", parentName);
                    AddInspectorRow("Anchored Position", FormatInspectorNumber(targetElement.positionX) + ", " + FormatInspectorNumber(targetElement.positionY));
                    AddInspectorRow("Size Delta", FormatInspectorNumber(targetElement.width) + " × " + FormatInspectorNumber(targetElement.height));
                    AddInspectorRow("Anchors", "Min (0.5, 0.5)   Max (0.5, 0.5)");
                    AddInspectorRow("Pivot", "(0.5, 0.5)");
                }

                if (targetElement.type == "Text")
                {
                    AddInspectorComponentHeader("Text", typeof(UnityEngine.UI.Text));
                    if (!string.IsNullOrEmpty(targetElement.text)) AddInspectorRow("Text", targetElement.text);
                    AddInspectorRow("Font size", targetElement.fontSize.ToString());
                    AddInspectorColorRow("Color", targetElement.color);
                    AddInspectorComponentHeader("Canvas Renderer", typeof(CanvasRenderer));
                }
                else if (targetElement.type == "Button")
                {
                    AddInspectorComponentHeader("Image", typeof(UnityEngine.UI.Image));
                    AddInspectorColorRow("Color", targetElement.color);
                    AddInspectorComponentHeader("Button", typeof(UnityEngine.UI.Button));
                    AddInspectorRow("Label", string.IsNullOrEmpty(targetElement.text) ? "None" : targetElement.text);
                    AddInspectorRow("On Click", "UnityEvent listeners: none declared");
                    AddInspectorComponentHeader("Canvas Renderer", typeof(CanvasRenderer));
                }
                else if (targetElement.type == "Image")
                {
                    AddInspectorComponentHeader("Image", typeof(UnityEngine.UI.Image));
                    AddInspectorAssetRow("Source Image", targetElement.spritePath);
                    AddInspectorColorRow("Color", targetElement.color);
                    AddInspectorComponentHeader("Canvas Renderer", typeof(CanvasRenderer));
                }
                AddConfiguredComponentPreviews(targetElement);
                AddRequiredComponentPreviews(targetElement.id);
            }
            else if (isSchema4Event)
            {
                UIWJsonValue binding = FindSchema4Event(selectedOperation.Id.Substring("v4-event:".Length));
                AddInspectorComponentHeader("UnityEvent Listener", typeof(UnityEngine.Events.UnityEventBase));
                if (binding != null)
                {
                    AddInspectorRow("Event", binding.Get("source").Get("eventPath").Scalar);
                    UIWJsonValue target = binding.Get("target");
                    UIWJsonValue targetComponent = FindSchema4Component(target.Get("componentId").Scalar);
                    AddInspectorRow("Target method", (targetComponent == null ? "Component" : ShortTypeName(targetComponent.Get("type").Scalar)) + "." + target.Get("method").Scalar);
                    AddInspectorRow("Call mode", binding.Get("mode").Scalar);
                    AddInspectorRow("Call state", binding.Get("callState").Scalar);
                    if (binding.Has("argument")) AddInspectorRow("Argument", FormatSchema4Value(binding.Get("argument")));
                }
            }
            else if (result != null && result.Document != null && result.Document.canvas != null && selectedOperation.TargetId == result.Document.canvas.id)
            {
                UIWJsonValue schema4CanvasObject = FindSchema4Object(selectedOperation.TargetId);
                AddInspectorComponentHeader("Rect Transform", typeof(RectTransform));
                if (schema4CanvasObject != null) AddSchema4ObjectPreview(schema4CanvasObject);
                else
                {
                    AddInspectorRow("Size", "Follows Canvas");
                    AddInspectorComponentHeader("Canvas", typeof(Canvas));
                    AddInspectorRow("Render mode", "Screen Space Overlay");
                    AddInspectorComponentHeader("Canvas Scaler", typeof(UnityEngine.UI.CanvasScaler));
                    AddInspectorRow("Scale mode", "Scale With Screen Size");
                    AddInspectorRow("Reference resolution", result.Document.canvas.referenceWidth + " × " + result.Document.canvas.referenceHeight);
                    AddInspectorRow("Match Width or Height", "0.5");
                    AddInspectorComponentHeader("Graphic Raycaster", typeof(UnityEngine.UI.GraphicRaycaster));
                }
                if (targetElement != null) AddConfiguredComponentPreviews(targetElement);
                else if (schema4CanvasObject != null)
                {
                    AddSchema4ComponentPreviews(selectedOperation.TargetId);
                    AddSchema4EventPreviews(selectedOperation.TargetId);
                }
            }
            else if (isConfiguredComponent)
            {
                AddInspectorComponentHeader(FindConfiguredComponentName(selectedOperation), typeof(MonoBehaviour));
            }
            else if (isSchema4Component)
            {
                UIWJsonValue schema4Component = FindSchema4Component(selectedOperation.Id.Substring("v4-component:".Length));
                System.Type componentType = null;
                if (schema4Component != null)
                {
                    string ignored;
                    UIWScriptBinder.TryResolveComponentType(schema4Component.Get("type").Scalar, out componentType, out ignored);
                }
                AddInspectorComponentHeader(schema4Component == null ? "Component" : ShortTypeName(schema4Component.Get("type").Scalar), componentType);
                if (schema4Component != null)
                {
                    UIWJsonValue properties = schema4Component.Get("properties");
                    for (int p = 0; p < properties.Items.Count; p++)
                    {
                        UIWJsonValue property = properties.Items[p];
                        AddInspectorRow(property.Get("path").Scalar, property.Get("value").ToJson(false));
                    }
                }
            }
            else if (selectedOperation.Id.StartsWith("requirecomponent:", StringComparison.Ordinal))
            {
                AddInspectorComponentHeader(GetRequiredComponentName(selectedOperation), typeof(Component));
                if (!string.IsNullOrWhiteSpace(selectedOperation.DependencyReason))
                    AddInspectorRow("Required by", selectedOperation.DependencyReason);
            }

            var dependencyOperations = new List<UIWPlannedOperation>(selectedOperation.DependsOn.Count);
            for (int i = 0; i < selectedOperation.DependsOn.Count; i++)
            {
                UIWPlannedOperation dependency = FindOperation(selectedOperation.DependsOn[i]);
                if (dependency != null) dependencyOperations.Add(dependency);
            }
            if (dependencyOperations.Count > 0)
            {
                Foldout requiredChanges = AddInspectorIconFoldout("Required changes (" + dependencyOperations.Count + ")", typeof(Component));
                for (int i = 0; i < dependencyOperations.Count; i++)
                {
                    UIWPlannedOperation dependency = dependencyOperations[i];
                    string reason;
                    selectedOperation.DependencyReasons.TryGetValue(dependency.Id, out reason);
                    AddRelatedOperation(dependency, reason, "Open the required change details.", requiredChanges);
                }
            }
            if (selectedOperation.RequiredByOperationIds.Count > 0)
            {
                var dependents = new List<UIWPlannedOperation>();
                for (int i = 0; i < selectedOperation.RequiredByOperationIds.Count; i++)
                {
                    string ownerId = selectedOperation.RequiredByOperationIds[i];
                    UIWPlannedOperation owner = FindOperation(ownerId);
                    if (owner != null) dependents.Add(owner);
                }
                if (dependents.Count > 0)
                {
                    Foldout usedBy = AddInspectorIconFoldout("Used by (" + dependents.Count + ")", typeof(Component));
                    for (int i = 0; i < dependents.Count; i++)
                        AddRelatedOperation(dependents[i], "This change needs the component shown above.", "Open the change that uses this component.", usedBy);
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

        private void AddInspectorComponentHeader(string label, System.Type componentType)
        {
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.minWidth = 0;
            header.style.marginTop = 5;
            header.style.marginBottom = 2;
            header.style.paddingLeft = 5;
            header.style.paddingRight = 5;
            header.style.paddingTop = 3;
            header.style.paddingBottom = 3;
            header.style.borderTopWidth = 1;
            header.style.borderLeftWidth = 1;
            header.style.borderRightWidth = 1;
            header.style.borderBottomWidth = 1;
            Color edge = EditorGUIUtility.isProSkin ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.60f, 0.60f, 0.60f);
            header.style.borderTopColor = edge;
            header.style.borderLeftColor = edge;
            header.style.borderRightColor = edge;
            header.style.borderBottomColor = edge;
            header.style.backgroundColor = EditorGUIUtility.isProSkin
                ? new Color(0.25f, 0.25f, 0.25f)
                : new Color(0.82f, 0.82f, 0.82f);
            var icon = new Image();
            icon.style.width = 16;
            icon.style.height = 16;
            icon.style.marginRight = 5;
            if (componentType != null) icon.image = GetInspectorTypeIcon(componentType);
            header.Add(icon);
            var title = new Label(label);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.fontSize = 12;
            title.style.minWidth = 0;
            title.style.flexGrow = 1;
            title.style.whiteSpace = WhiteSpace.Normal;
            header.Add(title);
            operationDetail.Add(header);
        }

        private void AddConfiguredComponentPreviews(UIWElement element)
        {
            if (result != null && result.Document != null && result.Document.schemaVersion == 4)
            {
                AddSchema4ComponentPreviews(element);
                AddSchema4EventPreviews(element.id);
                return;
            }
            bool hasScripts = element.scripts != null && element.scripts.Count > 0;
            bool hasComponents = element.components != null && element.components.Count > 0;
            if (!hasScripts && !hasComponents) return;
            AddInspectorSection("Components");
            AddConfiguredComponentRows(element, element.scripts, "script");
            AddConfiguredComponentRows(element, element.components, "component");
        }

        private void AddSchema4ComponentPreviews(UIWElement element)
        {
            AddSchema4ComponentPreviews(element.id);
        }

        private void AddSchema4ComponentPreviews(string objectId)
        {
            UIWJsonValue obj = FindSchema4Object(objectId);
            if (obj == null) return;
            UIWJsonValue components = obj.Get("components");
            if (components == null || components.Items.Count == 0) return;
            AddInspectorSection("Components");
            for (int i = 0; i < components.Items.Count; i++)
            {
                UIWJsonValue component = components.Items[i];
                string componentId = component.Get("id").Scalar;
                UIWPlannedOperation operation = FindOperation("v4-component:" + componentId);
                Type componentType = null;
                string ignored;
                UIWScriptBinder.TryResolveComponentType(component.Get("type").Scalar, out componentType, out ignored);
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.minWidth = 0;
                row.style.paddingTop = 2;
                row.style.paddingBottom = 2;
                var include = new Toggle();
                include.style.marginLeft = 0;
                include.style.marginRight = 3;
                include.SetValueWithoutNotify(operation != null && selectedOperationIds.Contains(operation.Id));
                include.SetEnabled(operation != null && !result.HasErrors);
                include.tooltip = "Include this Component and its configured property values.";
                include.RegisterValueChangedCallback(evt =>
                {
                    if (operation == null) return;
                    SetOperationSelected(operation, evt.newValue);
                    UpdateSelectionReview();
                });
                row.Add(include);
                var componentIcon = new Image { image = componentType == null ? EditorGUIUtility.IconContent("cs Script Icon").image : GetInspectorTypeIcon(componentType) };
                componentIcon.style.width = 16;
                componentIcon.style.height = 16;
                componentIcon.style.marginRight = 5;
                row.Add(componentIcon);
                var name = new Label(componentType == null ? component.Get("type").Scalar : componentType.Name);
                name.style.flexGrow = 1;
                name.style.minWidth = 0;
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.textOverflow = TextOverflow.Ellipsis;
                row.Add(name);
                if (operation != null)
                    row.RegisterCallback<ClickEvent>(evt =>
                    {
                        if (IsInsideControl(evt.target as VisualElement, row)) return;
                        selectedOperation = operation;
                        RenderOperationDetail();
                    });
                row.tooltip = "Compiled Component preview. Its custom Inspector UI is not invoked.";
                operationDetail.Add(row);
            }
        }

        private void AddSchema4EventPreviews(string objectId)
        {
            UIWDocument document = result == null ? null : result.Document;
            UIWJsonValue events = document == null || document.schema4 == null ? null : document.schema4.Root.Get("events");
            if (events == null) return;
            bool sectionAdded = false;
            for (int i = 0; i < events.Items.Count; i++)
            {
                UIWJsonValue binding = events.Items[i];
                if (!string.Equals(binding.Get("source").Get("objectId").Scalar, objectId, StringComparison.Ordinal)) continue;
                if (!sectionAdded) { AddInspectorSection("Events"); sectionAdded = true; }
                UIWPlannedOperation operation = FindOperation("v4-event:" + binding.Get("id").Scalar);
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.minWidth = 0;
                var include = new Toggle();
                include.style.marginLeft = 0;
                include.style.marginRight = 3;
                include.SetValueWithoutNotify(operation != null && selectedOperationIds.Contains(operation.Id));
                include.SetEnabled(operation != null && !result.HasErrors);
                include.tooltip = "Include this persistent UnityEvent listener.";
                include.RegisterValueChangedCallback(evt =>
                {
                    if (operation == null) return;
                    SetOperationSelected(operation, evt.newValue);
                    UpdateSelectionReview();
                });
                row.Add(include);
                var label = new Label(operation == null ? binding.Get("source").Get("eventPath").Scalar : operation.DisplayLabel);
                label.style.flexGrow = 1;
                label.style.minWidth = 0;
                label.style.whiteSpace = WhiteSpace.Normal;
                row.Add(label);
                if (operation != null) row.RegisterCallback<ClickEvent>(evt =>
                {
                    if (IsInsideControl(evt.target as VisualElement, row)) return;
                    selectedOperation = operation;
                    RenderOperationDetail();
                });
                operationDetail.Add(row);
            }
        }

        private UIWJsonValue FindSchema4Object(string objectId)
        {
            UIWDocument document = result == null ? null : result.Document;
            UIWJsonValue objects = document == null || document.schema4 == null ? null : document.schema4.Root.Get("objects");
            if (objects == null) return null;
            for (int i = 0; i < objects.Items.Count; i++)
                if (string.Equals(objects.Items[i].Get("id").Scalar, objectId, StringComparison.Ordinal)) return objects.Items[i];
            return null;
        }

        private UIWJsonValue FindSchema4Component(string componentId)
        {
            UIWDocument document = result == null ? null : result.Document;
            UIWJsonValue objects = document == null || document.schema4 == null ? null : document.schema4.Root.Get("objects");
            if (objects == null) return null;
            for (int i = 0; i < objects.Items.Count; i++)
            {
                UIWJsonValue components = objects.Items[i].Get("components");
                for (int c = 0; c < components.Items.Count; c++)
                    if (string.Equals(components.Items[c].Get("id").Scalar, componentId, StringComparison.Ordinal)) return components.Items[c];
            }
            return null;
        }

        private UIWJsonValue FindSchema4Event(string eventId)
        {
            UIWDocument document = result == null ? null : result.Document;
            UIWJsonValue events = document == null || document.schema4 == null ? null : document.schema4.Root.Get("events");
            if (events == null) return null;
            for (int i = 0; i < events.Items.Count; i++)
                if (string.Equals(events.Items[i].Get("id").Scalar, eventId, StringComparison.Ordinal)) return events.Items[i];
            return null;
        }

        private void AddSchema4ObjectPreview(UIWJsonValue obj)
        {
            UIWJsonValue rect = obj.Get("rectTransform");
            AddInspectorRow("Parent", obj.Get("parentId").Kind == UIWJsonValue.ValueKind.Null ? "Scene root" : GetDocumentObjectName(obj.Get("parentId").Scalar));
            AddInspectorRow("Active", obj.Get("active").Scalar);
            AddInspectorRow("Anchors Min", FormatSchema4Value(rect.Get("anchorMin")));
            AddInspectorRow("Anchors Max", FormatSchema4Value(rect.Get("anchorMax")));
            AddInspectorRow("Pivot", FormatSchema4Value(rect.Get("pivot")));
            AddInspectorRow("Anchored Position", FormatSchema4Value(rect.Get("anchoredPosition3D")));
            if (rect.Get("sizeMode").Scalar == "offsets")
            {
                AddInspectorRow("Offset Min", FormatSchema4Value(rect.Get("offsetMin")));
                AddInspectorRow("Offset Max", FormatSchema4Value(rect.Get("offsetMax")));
            }
            else AddInspectorRow("Size Delta", FormatSchema4Value(rect.Get("sizeDelta")));
            AddInspectorRow("Rotation", FormatSchema4Value(rect.Get("localRotationEuler")));
            AddInspectorRow("Scale", FormatSchema4Value(rect.Get("localScale")));
            UIWJsonValue canvas = obj.Get("canvas");
            if (canvas == null) return;
            AddInspectorComponentHeader("Canvas", typeof(Canvas));
            AddInspectorRow("Render mode", canvas.Get("renderMode").Scalar);
            UIWJsonValue sorting = canvas.Get("sorting");
            if (sorting != null)
            {
                if (sorting.Has("layerName")) AddInspectorRow("Sorting Layer", sorting.Get("layerName").Scalar);
                if (sorting.Has("order")) AddInspectorRow("Order in Layer", sorting.Get("order").Scalar);
                if (sorting.Has("overrideSorting")) AddInspectorRow("Override Sorting", sorting.Get("overrideSorting").Scalar);
            }
            UIWJsonValue scaler = canvas.Get("scaler");
            AddInspectorComponentHeader("Canvas Scaler", typeof(UnityEngine.UI.CanvasScaler));
            AddInspectorRow("UI Scale Mode", scaler.Get("mode").Scalar);
            if (scaler.Has("scaleFactor")) AddInspectorRow("Scale Factor", scaler.Get("scaleFactor").Scalar);
            if (scaler.Has("referenceResolution")) AddInspectorRow("Reference Resolution", FormatSchema4Value(scaler.Get("referenceResolution")));
            if (scaler.Has("screenMatchMode")) AddInspectorRow("Screen Match Mode", scaler.Get("screenMatchMode").Scalar);
            if (scaler.Has("matchWidthOrHeight")) AddInspectorRow("Match Width or Height", scaler.Get("matchWidthOrHeight").Scalar);
            if (scaler.Has("referencePixelsPerUnit")) AddInspectorRow("Reference Pixels Per Unit", scaler.Get("referencePixelsPerUnit").Scalar);
            if (scaler.Has("physicalUnit")) AddInspectorRow("Physical Unit", scaler.Get("physicalUnit").Scalar);
            if (scaler.Has("fallbackScreenDpi")) AddInspectorRow("Fallback Screen DPI", scaler.Get("fallbackScreenDpi").Scalar);
            if (scaler.Has("defaultSpriteDpi")) AddInspectorRow("Default Sprite DPI", scaler.Get("defaultSpriteDpi").Scalar);
            if (scaler.Has("dynamicPixelsPerUnit")) AddInspectorRow("Dynamic Pixels Per Unit", scaler.Get("dynamicPixelsPerUnit").Scalar);
            AddInspectorComponentHeader("Graphic Raycaster", typeof(UnityEngine.UI.GraphicRaycaster));
            UIWJsonValue raycaster = canvas.Get("raycaster");
            AddInspectorRow("Enabled", raycaster.Get("enabled").Scalar);
            if (raycaster.Has("ignoreReversedGraphics")) AddInspectorRow("Ignore Reversed Graphics", raycaster.Get("ignoreReversedGraphics").Scalar);
            if (raycaster.Has("blockingObjects")) AddInspectorRow("Blocking Objects", raycaster.Get("blockingObjects").Scalar);
        }

        private static string FormatSchema4Value(UIWJsonValue value)
        {
            if (value == null) return "—";
            if (value.Kind == UIWJsonValue.ValueKind.Object)
            {
                var parts = new List<string>(value.Properties.Count);
                for (int i = 0; i < value.Properties.Count; i++) parts.Add(value.Properties[i].Name + ": " + FormatSchema4Value(value.Properties[i].Value));
                return "(" + string.Join(", ", parts.ToArray()) + ")";
            }
            if (value.Kind == UIWJsonValue.ValueKind.Array)
            {
                var parts = new List<string>(value.Items.Count);
                for (int i = 0; i < value.Items.Count; i++) parts.Add(FormatSchema4Value(value.Items[i]));
                return "[" + string.Join(", ", parts.ToArray()) + "]";
            }
            return value.Kind == UIWJsonValue.ValueKind.String ? value.Scalar : value.ToJson(false);
        }

        private void AddConfiguredComponentRows(UIWElement element, List<UIWComponentConfig> configs, string listName)
        {
            if (configs == null) return;
            for (int i = 0; i < configs.Count; i++)
            {
                UIWComponentConfig config = configs[i];
                if (config == null || string.IsNullOrWhiteSpace(config.className)) continue;
                string operationId = "configured:" + element.id + ":" + listName + ":" + config.className;
                UIWPlannedOperation operation = FindOperation(operationId);
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.minWidth = 0;
                row.style.paddingTop = 2;
                row.style.paddingBottom = 2;

                var include = new Toggle();
                include.style.marginLeft = 0;
                include.style.marginRight = 3;
                include.SetValueWithoutNotify(operation != null && selectedOperationIds.Contains(operation.Id));
                include.SetEnabled(operation != null && !result.HasErrors);
                include.tooltip = "Include this compiled component operation. Its custom Inspector and fields are not previewed here.";
                include.RegisterValueChangedCallback(evt =>
                {
                    if (operation == null) return;
                    SetOperationSelected(operation, evt.newValue);
                    UpdateSelectionReview();
                });
                row.Add(include);

                System.Type componentType;
                string resolveError;
                bool resolved = UIWScriptBinder.TryResolveComponentType(config.className, out componentType, out resolveError);
                if (resolved && IsBuiltInUguiPreview(componentType))
                {
                    AddInspectorComponentHeader(ShortTypeName(config.className), componentType);
                    continue;
                }
                Texture iconTexture = resolved
                    ? GetInspectorTypeIcon(componentType)
                    : EditorGUIUtility.IconContent("console.warnicon.sml").image;
                var icon = new Image { image = iconTexture };
                icon.style.width = 16;
                icon.style.height = 16;
                icon.style.marginRight = 5;
                row.Add(icon);

                var name = new Label(ShortTypeName(config.className));
                name.style.flexGrow = 1;
                name.style.flexShrink = 1;
                name.style.minWidth = 0;
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.textOverflow = TextOverflow.Ellipsis;
                row.Add(name);
                row.tooltip = "Compiled component on " + ElementName(element) + ". Custom Inspector UI is not included in this read-only preview.";
                operationDetail.Add(row);
            }
        }

        private static bool IsBuiltInUguiPreview(System.Type componentType)
        {
            if (componentType == null) return false;
            if (componentType == typeof(UnityEngine.Canvas) || componentType == typeof(RectTransform) ||
                componentType == typeof(CanvasRenderer)) return true;
            return string.Equals(componentType.Namespace, "UnityEngine.UI", StringComparison.Ordinal);
        }

        private void AddRequiredComponentPreviews(string elementId)
        {
            if (result == null) return;
            List<UIWPlannedOperation> targetOperations;
            if (!operationsByTarget.TryGetValue(elementId, out targetOperations)) return;
            var requiredOperations = new List<UIWPlannedOperation>();
            for (int i = 0; i < targetOperations.Count; i++)
            {
                UIWPlannedOperation operation = targetOperations[i];
                if (operation.Kind == "Unity dependency") requiredOperations.Add(operation);
            }
            if (requiredOperations.Count == 0) return;

            Foldout requiredComponents = AddInspectorIconFoldout("Required components (" + requiredOperations.Count + ")", typeof(Component));
            for (int i = 0; i < requiredOperations.Count; i++)
                AddRequiredComponentRow(requiredOperations[i], requiredComponents);
        }

        private void AddRequiredComponentRow(UIWPlannedOperation operation, Foldout parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minWidth = 0;
            System.Type requiredType = ResolveRequiredComponentType(operation);
            var icon = new Image { image = requiredType == null ? GetInspectorTypeIcon(typeof(Component)) : GetInspectorTypeIcon(requiredType) };
            icon.style.width = 16;
            icon.style.height = 16;
            icon.style.marginRight = 5;
            row.Add(icon);
            var name = new Label("Required: " + GetRequiredComponentName(operation));
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            name.style.minWidth = 0;
            name.style.whiteSpace = WhiteSpace.Normal;
            row.Add(name);
            var state = new Label(selectedOperationIds.Contains(operation.Id) ? "Included" : "Not included");
            state.style.fontSize = 10;
            state.style.opacity = 0.72f;
            row.Add(state);
            row.tooltip = operation.DependencyReason ?? "Required by another selected component.";
            parent.Add(row);
            if (!string.IsNullOrWhiteSpace(operation.DependencyReason))
            {
                var reason = new Label(operation.DependencyReason);
                reason.style.whiteSpace = WhiteSpace.Normal;
                reason.style.marginLeft = 21;
                reason.style.opacity = 0.75f;
                parent.Add(reason);
            }
        }

        private Foldout AddInspectorIconFoldout(string title, System.Type iconType)
        {
            var foldout = new Foldout { text = title, value = false };
            foldout.style.minWidth = 0;
            foldout.style.marginTop = 4;
            foldout.contentContainer.style.minWidth = 0;
            foldout.tooltip = "Expand to view related component changes.";
            Toggle header = foldout.Q<Toggle>(className: Foldout.toggleUssClassName);
            if (header != null)
            {
                var icon = new Image { image = GetInspectorTypeIcon(iconType) };
                icon.style.width = 16;
                icon.style.height = 16;
                icon.style.marginRight = 4;
                icon.pickingMode = PickingMode.Ignore;
                header.Insert(Math.Min(1, header.childCount), icon);
            }
            operationDetail.Add(foldout);
            return foldout;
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
            if (string.IsNullOrWhiteSpace(valueText)) return;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 1;
            row.style.marginBottom = 1;
            row.style.minWidth = 0;
            row.style.width = Length.Percent(100);

            var label = new Label(labelText);
            label.style.width = Length.Percent(38);
            label.style.minWidth = 76;
            label.style.flexShrink = 1;
            label.style.marginTop = 3;
            label.style.opacity = 0.72f;
            label.style.whiteSpace = WhiteSpace.Normal;
            row.Add(label);

            var field = new VisualElement();
            field.style.flexDirection = FlexDirection.Row;
            field.style.alignItems = Align.FlexStart;
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.minWidth = 0;
            field.style.marginBottom = 2;
            field.style.paddingLeft = 4;
            field.style.paddingRight = 4;
            field.style.paddingTop = 2;
            field.style.paddingBottom = 2;
            field.style.borderTopWidth = 1;
            field.style.borderLeftWidth = 1;
            field.style.borderRightWidth = 1;
            field.style.borderBottomWidth = 1;
            Color fieldEdge = EditorGUIUtility.isProSkin ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.64f, 0.64f, 0.64f);
            field.style.borderTopColor = fieldEdge;
            field.style.borderLeftColor = fieldEdge;
            field.style.borderRightColor = fieldEdge;
            field.style.borderBottomColor = fieldEdge;
            field.style.backgroundColor = EditorGUIUtility.isProSkin
                ? new Color(0.16f, 0.16f, 0.16f)
                : new Color(0.96f, 0.96f, 0.96f);
            var value = new Label(valueText);
            value.style.flexGrow = 1;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            value.style.whiteSpace = WhiteSpace.Normal;
            field.Add(value);
            row.Add(field);
            operationDetail.Add(row);
        }

        private void AddInspectorAssetRow(string labelText, string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                AddInspectorRow(labelText, "None");
                return;
            }

            Sprite sprite = null;
            try { sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath); }
            catch (Exception) { /* Report this reference as unavailable; keep rendering the rest of the Inspector. */ }
            if (sprite == null)
            {
                AddInspectorRow(labelText, "Unavailable as Sprite · " + assetPath);
                return;
            }

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 1;
            row.style.marginBottom = 1;
            row.style.minWidth = 0;
            row.style.width = Length.Percent(100);

            var label = new Label(labelText);
            label.style.width = Length.Percent(38);
            label.style.minWidth = 76;
            label.style.flexShrink = 1;
            label.style.marginTop = 3;
            label.style.opacity = 0.72f;
            label.style.whiteSpace = WhiteSpace.Normal;
            row.Add(label);

            string selectedPath = assetPath;
            var assetButton = new UnityEngine.UIElements.Button(() =>
            {
                try
                {
                    Sprite currentSprite = AssetDatabase.LoadAssetAtPath<Sprite>(selectedPath);
                    if (currentSprite == null) return;
                    Selection.activeObject = currentSprite;
                    EditorGUIUtility.PingObject(currentSprite);
                }
                catch (Exception)
                {
                    // A reimport/deletion between analysis and click should not break the window.
                }
            });
            assetButton.style.flexDirection = FlexDirection.Row;
            assetButton.style.alignItems = Align.Center;
            assetButton.style.justifyContent = Justify.FlexStart;
            assetButton.style.flexGrow = 1;
            assetButton.style.flexShrink = 1;
            assetButton.style.minWidth = 0;
            assetButton.style.unityTextAlign = TextAnchor.MiddleLeft;
            assetButton.tooltip = "Select and ping in the Project window\n" + assetPath + "\nIf this reference becomes unavailable, analyze the document again.";
            Texture spriteThumbnail = null;
            try { spriteThumbnail = AssetPreview.GetMiniThumbnail(sprite); }
            catch (Exception) { /* Fall back to Unity's type icon below. */ }
            if (spriteThumbnail == null)
            {
                try { spriteThumbnail = EditorGUIUtility.ObjectContent(sprite, typeof(Sprite)).image; }
                catch (Exception) { /* A missing icon is preferable to a broken Inspector. */ }
            }
            var thumbnail = new Image { image = spriteThumbnail };
            thumbnail.style.width = 16;
            thumbnail.style.height = 16;
            thumbnail.style.marginRight = 5;
            thumbnail.pickingMode = PickingMode.Ignore;
            assetButton.Add(thumbnail);
            var assetName = new Label(sprite.name);
            assetName.style.flexGrow = 1;
            assetName.style.flexShrink = 1;
            assetName.style.minWidth = 0;
            assetName.style.whiteSpace = WhiteSpace.Normal;
            assetName.pickingMode = PickingMode.Ignore;
            assetButton.Add(assetName);
            row.Add(assetButton);
            operationDetail.Add(row);
        }

        private void AddInspectorColorRow(string labelText, float[] values)
        {
            if (values == null || values.Length < 4)
            {
                AddInspectorRow(labelText, "(not set)");
                return;
            }

            // Preserve HDR values in the numeric readout; clamp only the swatch because the UI
            // Toolkit color preview is an SDR display.
            var swatch = new Color(Mathf.Clamp01(values[0]), Mathf.Clamp01(values[1]), Mathf.Clamp01(values[2]), Mathf.Clamp01(values[3]));
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 1;
            row.style.marginBottom = 1;
            row.style.minWidth = 0;
            row.style.width = Length.Percent(100);
            var label = new Label(labelText);
            label.style.width = Length.Percent(38);
            label.style.minWidth = 76;
            label.style.flexShrink = 1;
            label.style.marginTop = 3;
            label.style.opacity = 0.72f;
            label.style.whiteSpace = WhiteSpace.Normal;
            row.Add(label);

            var field = MakeInspectorValueField();
            field.style.flexDirection = FlexDirection.Row;
            field.style.alignItems = Align.Center;
            var chip = new VisualElement();
            chip.style.width = 22;
            chip.style.height = 16;
            chip.style.flexShrink = 0;
            chip.style.marginRight = 6;
            chip.style.borderTopWidth = 1;
            chip.style.borderBottomWidth = 1;
            chip.style.borderLeftWidth = 1;
            chip.style.borderRightWidth = 1;
            chip.style.borderTopColor = EditorGUIUtility.isProSkin ? new Color(0.06f, 0.06f, 0.06f) : new Color(0.45f, 0.45f, 0.45f);
            chip.style.borderBottomColor = chip.style.borderTopColor;
            chip.style.borderLeftColor = chip.style.borderTopColor;
            chip.style.borderRightColor = chip.style.borderTopColor;
            chip.style.backgroundColor = swatch;
            chip.tooltip = "Color preview (swatch is clamped for display; numeric values preserve HDR).";
            field.Add(chip);
            var value = new Label(FormatInspectorColor(values));
            value.style.flexGrow = 1;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            value.style.whiteSpace = WhiteSpace.Normal;
            field.Add(value);
            row.Add(field);
            operationDetail.Add(row);
        }

        private VisualElement MakeInspectorValueField()
        {
            var field = new VisualElement();
            field.style.flexDirection = FlexDirection.Row;
            field.style.alignItems = Align.FlexStart;
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.minWidth = 0;
            field.style.marginBottom = 2;
            field.style.paddingLeft = 4;
            field.style.paddingRight = 4;
            field.style.paddingTop = 2;
            field.style.paddingBottom = 2;
            field.style.borderTopWidth = 1;
            field.style.borderLeftWidth = 1;
            field.style.borderRightWidth = 1;
            field.style.borderBottomWidth = 1;
            Color fieldEdge = EditorGUIUtility.isProSkin ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.64f, 0.64f, 0.64f);
            field.style.borderTopColor = fieldEdge;
            field.style.borderLeftColor = fieldEdge;
            field.style.borderRightColor = fieldEdge;
            field.style.borderBottomColor = fieldEdge;
            field.style.backgroundColor = EditorGUIUtility.isProSkin ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.96f, 0.96f, 0.96f);
            return field;
        }

        private static Texture GetInspectorTypeIcon(System.Type type)
        {
            try
            {
                if (type == null || type == typeof(Component)) return EditorGUIUtility.IconContent("cs Script Icon").image;
                Texture icon = AssetPreview.GetMiniTypeThumbnail(type);
                if (icon == null) icon = EditorGUIUtility.ObjectContent(null, type).image;
                if (icon == null || (type != typeof(GameObject) && type != typeof(RectTransform) && icon == EditorGUIUtility.ObjectContent(null, typeof(Component)).image))
                    icon = EditorGUIUtility.IconContent("cs Script Icon").image;
                return icon;
            }
            catch (Exception)
            {
                return EditorGUIUtility.IconContent("cs Script Icon").image;
            }
        }

        private static System.Type ResolveRequiredComponentType(UIWPlannedOperation operation)
        {
            if (operation == null || string.IsNullOrEmpty(operation.Id)) return null;
            int separator = operation.Id.LastIndexOf(':');
            if (separator < 0 || separator == operation.Id.Length - 1) return null;
            try
            {
                System.Type type;
                string error;
                return UIWScriptBinder.TryResolveComponentType(operation.Id.Substring(separator + 1), out type, out error) ? type : null;
            }
            catch (Exception) { return null; }
        }

        private void AddRelatedOperation(UIWPlannedOperation related, string reason, string tooltip, VisualElement parent = null)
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
            (parent ?? operationDetail).Add(item);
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
            if (string.IsNullOrEmpty(operation.Kind)) return "Review change";
            if (operation.Kind == "Unity dependency") return "Add automatically (required)";
            if (operation.Kind == "Add component") return "Add component";
            if (operation.Kind == "Update component") return "Update component";
            if (operation.Kind == "Disable") return "Disable";
            if (operation.Kind == "Add" || operation.Kind == "Update") return operation.Kind;
            if (operation.Kind.StartsWith("Keep", StringComparison.Ordinal)) return "Keep existing setup";
            return operation.Kind;
        }

        private static StatusTone? GetOperationActionTone(UIWPlannedOperation operation)
        {
            if (operation == null) return null;
            if (operation.Kind == "Add" || operation.Kind == "Add component" || operation.Kind == "Unity dependency")
                return StatusTone.Success;
            if (operation.Kind == "Update" || operation.Kind == "Update component")
                return StatusTone.Warning;
            return null;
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
            if (element == null) return "(unnamed)";
            if (!string.IsNullOrWhiteSpace(element.name)) return element.name;
            return string.IsNullOrWhiteSpace(element.type) ? "(unnamed)" : element.type;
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
            return operation != null && operation.TargetId == (result == null || result.Document == null || result.Document.canvas == null ? string.Empty : result.Document.canvas.id)
                ? "Canvas" : "Scene input setup";
        }

        private void FocusOperation(string id)
        {
            UIWPlannedOperation target = FindOperation(id);
            if (target == null || hierarchyList == null || hierarchyEntries == null) return;
            operationSearchQuery = string.Empty;
            operationSearchField?.SetValueWithoutNotify(string.Empty);
            RebuildHierarchyFilter(string.Empty);
            for (int i = 0; i < hierarchyEntries.Count; i++)
            {
                if (hierarchyEntries[i].Id != target.TargetId) continue;
                hierarchyList?.SetSelectionById(hierarchyEntries[i].TreeId);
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
                    else if (i == 2) countTone = StatusTone.Info;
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
            if (diagnostic == null) return;
            EditorGUIUtility.systemCopyBuffer = FormatDiagnosticForCopy(diagnostic);
        }

        private void CopySelectedDiagnostic()
        {
            if (selectedDiagnostic == null) return;
            CopyDiagnostic(selectedDiagnostic);
            if (copySelectedDiagnosticButton != null) copySelectedDiagnosticButton.text = "Copied";
        }

        private void SetBuildActionStatus(string message, bool copyable)
        {
            if (buildActionHelp != null) buildActionHelp.text = message ?? string.Empty;
            if (copyBuildMessageButton == null) return;
            copyBuildMessageButton.text = "Copy build log";
            if (buildMessageActions != null)
                buildMessageActions.style.display = copyable && !string.IsNullOrWhiteSpace(message) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void CopyBuildMessage()
        {
            string message = buildActionHelp == null ? string.Empty : buildActionHelp.text;
            if (string.IsNullOrWhiteSpace(message)) return;
            string documentPath = source == null ? "(none)" : AssetDatabase.GetAssetPath(source);
            Scene scene = SceneManager.GetActiveScene();
            string schema = result == null || result.Document == null ? "unknown" : result.Document.schemaVersion.ToString();
            EditorGUIUtility.systemCopyBuffer = "UIWeaver build log\nUnity: " + Application.unityVersion + "\nDocument: " + documentPath +
                "\nSchema: " + schema + "\nScene: " + (scene.IsValid() ? scene.path : "(none)") + "\nMessage: " + message +
                "\n";
            if (copyBuildMessageButton != null) copyBuildMessageButton.text = "Copied";
        }

        private void CopyAllDiagnostics()
        {
            if (result == null) return;
            var diagnostics = new List<string>();
            for (int i = 0; i < result.Diagnostics.Count; i++)
                if (result.Diagnostics[i] != null)
                    diagnostics.Add(FormatDiagnosticForCopy(result.Diagnostics[i]));
            if (diagnostics.Count > 0)
            {
                EditorGUIUtility.systemCopyBuffer = string.Join("\n\n---\n\n", diagnostics.ToArray());
                if (copyAllDiagnosticsButton != null) copyAllDiagnosticsButton.text = "Copied";
            }
        }

        private string FormatDiagnosticForCopy(UIWPreflightDiagnostic diagnostic)
        {
            if (diagnostic == null) return "UIWeaver diagnostic (details unavailable).";
            string documentPath = source == null ? "(none)" : AssetDatabase.GetAssetPath(source);
            string schema = result == null || result.Document == null ? "unknown" : result.Document.schemaVersion.ToString();
            return "UIWeaver diagnostic (" + diagnostic.Severity + ")\nUnity: " + Application.unityVersion + "\nDocument: " + documentPath + "\nSchema: " + schema + "\nCode: " + diagnostic.Code +
                "\nLocation: " + diagnostic.Location + "\nMessage: " + diagnostic.Message +
                "\n";
        }

        private int CountDiagnostics(UIWDiagnosticSeverity severity)
        {
            int count = 0;
            for (int i = 0; i < result.Diagnostics.Count; i++)
                if (result.Diagnostics[i] != null && result.Diagnostics[i].Severity == severity) count++;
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
