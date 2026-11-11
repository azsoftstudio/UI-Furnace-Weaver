using System;
using System.Collections.Generic;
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
            public string Display;
            public int Depth;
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

        private TextAsset source;
        private UIWPreflightResult result;
        private Foldout diagnosticsFoldout;
        private Foldout hierarchyFoldout;
        private Foldout operationsFoldout;
        private VisualElement diagnosticDetail;
        private VisualElement operationDetail;
        private ListView diagnosticList;
        private ListView hierarchyList;
        private ListView operationList;
        private ToolbarSearchField operationSearchField;
        private Toggle selectAllToggle;
        private List<UIWHierarchyEntry> hierarchyEntries;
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
        private readonly HashSet<string> expandedGroupKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Foldout technicalDetailsFoldout;
        private readonly HashSet<string> selectedOperationIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> knownOperationIds = new HashSet<string>(StringComparer.Ordinal);
        private string operationSearchQuery = string.Empty;
        private string analyzedDocumentText;
        private string analyzedScenePath;
        private int analyzedSceneHandle;

        public void SetDocument(TextAsset document)
        {
            source = document;
            result = null;
            selectedDiagnostic = null;
            selectedOperation = null;
            selectedOperationIds.Clear();
            knownOperationIds.Clear();
            expandedGroupKeys.Clear();
            operationSearchQuery = string.Empty;
            if (rootVisualElement != null) RebuildReport();
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.style.paddingLeft = 8;
            rootVisualElement.style.paddingRight = 8;
            rootVisualElement.style.paddingTop = 6;
            rootVisualElement.style.paddingBottom = 6;

            var toolbar = new Toolbar();
            var windowTitle = new Label("UI Weaver Document Builder") { name = "window-title" };
            windowTitle.style.fontSize = 15;
            windowTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            toolbar.Add(windowTitle);
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            toolbar.Add(spacer);
            rootVisualElement.Add(toolbar);

            var sourceRow = new VisualElement();
            sourceRow.style.flexDirection = FlexDirection.Row;
            sourceRow.style.alignItems = Align.Center;
            sourceRow.style.marginTop = 6;
            sourceRow.style.marginBottom = 6;
            var picker = new ObjectField("Document")
            {
                objectType = typeof(TextAsset),
                allowSceneObjects = false,
                value = source
            };
            picker.style.flexGrow = 1;
            picker.RegisterValueChangedCallback(evt =>
            {
                source = evt.newValue as TextAsset;
                result = null;
                selectedDiagnostic = null;
                selectedOperation = null;
                selectedOperationIds.Clear();
                knownOperationIds.Clear();
                expandedGroupKeys.Clear();
                operationSearchQuery = string.Empty;
                RebuildReport();
            });
            sourceRow.Add(picker);

            var analyzeButton = new UnityEngine.UIElements.Button(Analyze) { text = "Analyze" };
            analyzeButton.style.marginLeft = 4;
            sourceRow.Add(analyzeButton);
            rootVisualElement.Add(sourceRow);

            resultSummary = new VisualElement();
            resultSummary.style.marginBottom = 4;
            rootVisualElement.Add(resultSummary);

            workflowStatus = new Label();
            workflowStatus.style.unityFontStyleAndWeight = FontStyle.Bold;
            workflowStatus.style.marginTop = 4;
            workflowStatus.style.marginBottom = 4;
            rootVisualElement.Add(workflowStatus);

            readOnlyNote = new Label();
            readOnlyNote.style.fontSize = 11;
            readOnlyNote.style.opacity = 0.72f;
            readOnlyNote.style.marginBottom = 10;
            rootVisualElement.Add(readOnlyNote);

            copyAllErrorsButton = new ToolbarButton(CopyAllErrors) { text = "Copy All Errors" };
            copyAllErrorsButton.SetEnabled(false);
            copyAllErrorsButton.style.display = DisplayStyle.None;
            rootVisualElement.Add(copyAllErrorsButton);

            diagnosticsFoldout = new Foldout { text = "Diagnostics", value = false };
            diagnosticsFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureDiagnosticList();
            });
            rootVisualElement.Add(diagnosticsFoldout);

            hierarchyFoldout = new Foldout { text = "Document Hierarchy", value = false };
            hierarchyFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureHierarchyList();
            });
            rootVisualElement.Add(hierarchyFoldout);

            operationsFoldout = new Foldout { text = "Proposed Changes", value = false };
            operationsFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) EnsureOperationList();
            });
            rootVisualElement.Add(operationsFoldout);

            buildSelectedButton = new UnityEngine.UIElements.Button { text = "Build Selected" };
            buildSelectedButton.SetEnabled(false);
            buildSelectedButton.clicked += BuildSelected;
            buildSelectedButton.style.marginTop = 8;
            buildSelectedButton.style.display = DisplayStyle.None;
            rootVisualElement.Add(buildSelectedButton);
            buildActionHelp = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            buildActionHelp.style.display = DisplayStyle.None;
            rootVisualElement.Add(buildActionHelp);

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
                readOnlyNote.text = "READ-ONLY  ·  Target scene: " + SceneManager.GetActiveScene().name + "  ·  Analysis does not modify your scene.";
            if (result == null)
            {
                if (workflowStatus != null) workflowStatus.text = "STEP 1  ·  Choose a document, then Analyze to prepare a read-only plan.";
                if (buildSelectedButton != null) buildSelectedButton.style.display = DisplayStyle.None;
                if (buildActionHelp != null) buildActionHelp.style.display = DisplayStyle.None;
                resultSummary.Clear();
                AddStatusPanel("NOT ANALYZED", source == null ? "Choose a UIW JSON document to begin." : "Ready to analyze " + source.name + ".", null, StatusTone.Neutral);
                copyAllErrorsButton?.SetEnabled(false);
                if (copyAllErrorsButton != null) copyAllErrorsButton.style.display = DisplayStyle.None;
                diagnosticsFoldout.text = "Diagnostics";
                hierarchyFoldout.text = "Document Hierarchy";
                operationsFoldout.text = "Proposed Changes";
                diagnosticsFoldout.contentContainer.Clear();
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
            string state = result.HasErrors ? "ERRORS FOUND" : "READY";
            if (workflowStatus != null)
                workflowStatus.text = result.HasErrors
                    ? "ANALYSIS FOUND ISSUES  ·  Review Diagnostics before continuing."
                    : "STEP 2  ·  Review the proposed changes, choose what to include, then build the selection.";
            if (buildSelectedButton != null) buildSelectedButton.style.display = DisplayStyle.Flex;
            if (buildActionHelp != null)
            {
                buildActionHelp.text = result.HasErrors
                    ? "Resolve the reported errors before Build."
                    : result.Operations.Count == 0
                        ? "No changes were proposed for this document."
                        : "Build applies only the selected changes. The scene remains unsaved, and the operation can be undone with Unity Undo.";
                buildActionHelp.style.display = DisplayStyle.Flex;
            }
            string documentLabel = source == null ? "(no document)" : source.name;
            string schemaLabel = result.Document == null ? string.Empty : "  •  Schema " + result.Document.schemaVersion + "  •  Revision " + result.Document.version;
            resultSummary.Clear();
            string[] counts =
            {
                errors + " ERRORS",
                warnings + " WARNINGS",
                infos + " NOTES",
                result.Operations.Count + " CHANGES"
            };
            AddStatusPanel(state, documentLabel + schemaLabel, counts,
                result.HasErrors ? StatusTone.Error : StatusTone.Success);
            copyAllErrorsButton?.SetEnabled(errors > 0);
            if (copyAllErrorsButton != null) copyAllErrorsButton.style.display = errors > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            diagnosticsFoldout.text = "Diagnostics  (" + result.Diagnostics.Count + ")";
            int elementCount = result.Document == null || result.Document.elements == null ? 0 : result.Document.elements.Count;
            hierarchyFoldout.text = "Document Hierarchy  (" + elementCount + ")";
            operationsFoldout.text = "Proposed Changes  (" + result.Operations.Count + ")";
            diagnosticsFoldout.contentContainer.Clear();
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
            var copy = new ToolbarButton { name = "copy", text = "Copy Error" };
            copy.clicked += () =>
            {
                UIWPreflightDiagnostic diagnostic = row.userData as UIWPreflightDiagnostic;
                if (diagnostic == null || diagnostic.Severity != UIWDiagnosticSeverity.Error) return;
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
            summary.text = diagnostic.Severity.ToString().ToUpperInvariant() + "  •  " + diagnostic.Code + "  •  " + diagnostic.Location + "  •  " + diagnostic.Message;
            summary.tooltip = diagnostic.Message;
            ToolbarButton copy = row.Q<ToolbarButton>("copy");
            copy.SetEnabled(diagnostic.Severity == UIWDiagnosticSeverity.Error);
            copy.text = "Copy Error";
        }

        private void RenderDiagnosticDetail()
        {
            if (diagnosticDetail == null) return;
            diagnosticDetail.Clear();
            if (selectedDiagnostic == null) return;
            var detail = new HelpBox(selectedDiagnostic.Message, ToHelpBoxType(selectedDiagnostic.Severity));
            diagnosticDetail.Add(detail);
        }

        private void EnsureHierarchyList()
        {
            if (hierarchyBuilt || hierarchyFoldout == null) return;
            hierarchyBuilt = true;
            if (result == null || result.Document == null || result.Document.elements == null)
            {
                hierarchyFoldout.Add(new Label("A valid document hierarchy is unavailable until analysis succeeds."));
                return;
            }

            UIWDocument document = result.Document;
            var childrenByParent = new Dictionary<string, List<UIWElement>>(StringComparer.Ordinal);
            for (int i = 0; i < document.elements.Count; i++)
            {
                UIWElement element = document.elements[i];
                string parentId = string.IsNullOrEmpty(element.parentId) ? document.canvas.id : element.parentId;
                List<UIWElement> children;
                if (!childrenByParent.TryGetValue(parentId, out children))
                {
                    children = new List<UIWElement>();
                    childrenByParent.Add(parentId, children);
                }
                children.Add(element);
            }

            hierarchyEntries = new List<UIWHierarchyEntry>(document.elements.Count + 1)
            {
                new UIWHierarchyEntry { Id = document.canvas.id, Display = "Canvas  •  " + document.name, Depth = 0 }
            };
            List<UIWElement> roots;
            if (childrenByParent.TryGetValue(document.canvas.id, out roots))
            {
                var pending = new Stack<UIWHierarchyEntry>();
                for (int i = roots.Count - 1; i >= 0; i--)
                    pending.Push(CreateHierarchyEntry(roots[i], 1));
                while (pending.Count > 0)
                {
                    UIWHierarchyEntry current = pending.Pop();
                    hierarchyEntries.Add(current);
                    List<UIWElement> children;
                    if (!childrenByParent.TryGetValue(current.Id, out children)) continue;
                    for (int i = children.Count - 1; i >= 0; i--)
                        pending.Push(CreateHierarchyEntry(children[i], current.Depth + 1));
                }
            }

            hierarchyList = new ListView(hierarchyEntries, 24, MakeHierarchyRow, BindHierarchyRow)
            {
                selectionType = SelectionType.Single,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
            };
            hierarchyList.style.height = Math.Min(320, Math.Max(48, hierarchyEntries.Count * 24));
            hierarchyFoldout.Add(hierarchyList);
        }

        private static UIWHierarchyEntry CreateHierarchyEntry(UIWElement element, int depth)
        {
            string name = string.IsNullOrWhiteSpace(element.name) ? element.type : element.name;
            return new UIWHierarchyEntry
            {
                Id = element.id,
                Display = name + "  •  " + element.type,
                Depth = depth
            };
        }

        private VisualElement MakeHierarchyRow()
        {
            var label = new Label { name = "hierarchy-label" };
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.fontSize = 12;
            return label;
        }

        private void BindHierarchyRow(VisualElement row, int index)
        {
            UIWHierarchyEntry entry = hierarchyEntries[index];
            Label label = row.Q<Label>("hierarchy-label");
            label.text = entry.Display;
            label.style.paddingLeft = 6 + entry.Depth * 14;
        }

        private void EnsureOperationList()
        {
            if (operationsBuilt || result == null) return;
            operationsBuilt = true;
            if (result.Operations.Count == 0)
            {
                operationsFoldout.Add(new Label("No proposed changes to show."));
                return;
            }
            var selectionBar = new VisualElement();
            selectionBar.style.flexDirection = FlexDirection.Row;
            selectionBar.style.alignItems = Align.Center;
            selectionBar.style.marginBottom = 4;
            selectAllToggle = new Toggle("Select all changes");
            selectAllToggle.tooltip = "Select or clear every proposed change. Partial selections are shown as mixed.";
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
            operationDetail.style.flexShrink = 0;
            operationDetail.style.flexBasis = StyleKeyword.Auto;
            operationDetail.style.height = StyleKeyword.Auto;
            operationDetail.style.marginTop = 8;
            operationDetail.style.paddingLeft = 8;
            operationDetail.style.paddingRight = 8;
            operationDetail.style.paddingTop = 6;
            operationDetail.style.paddingBottom = 6;
            operationDetail.style.borderTopWidth = 1;
            operationDetail.style.borderTopColor = EditorGUIUtility.isProSkin
                ? new Color(0.28f, 0.28f, 0.28f)
                : new Color(0.72f, 0.72f, 0.72f);
            operationsFoldout.Add(operationDetail);
            RenderOperationDetail();
            UpdateSelectionReview();
        }

        private VisualElement MakeOperationRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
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
            content.style.minWidth = 0;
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
                    : "BUILD STOPPED  ·  Review the build result and diagnostics.";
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
            selectionSummary.text = "Selected " + selectedCount + " of " + total + " changes. A group selects all of its related parts; items without a group stay individually selectable.";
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
                    : "Some selected changes need related changes that are not selected (" + conflictCount + " conflict(s)). Select the related change or deselect its dependent. Example: " + firstConflict;
                selectionDependencyHelp.style.display = conflictCount == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (buildSelectedButton != null)
            {
                buildSelectedButton.SetEnabled(result != null && !result.HasErrors && selectedCount > 0 && conflictCount == 0 && !UIWBuildProgressWindow.IsRunning);
                buildSelectedButton.tooltip = conflictCount > 0
                    ? "Resolve the selection dependencies before Build."
                    : "Apply the reviewed selection. Changes are undoable and the scene is not saved automatically.";
            }
            if (buildActionHelp != null && result != null && !result.HasErrors && result.Operations.Count > 0)
            {
                buildActionHelp.text = conflictCount > 0
                    ? "Resolve the dependency conflicts above before building."
                    : "Build applies only selected changes. The scene is not saved automatically; use Unity Undo to revert the build.";
            }
        }

        private void RenderOperationDetail()
        {
            if (operationDetail == null) return;
            operationDetail.Clear();
            if (selectedOperation == null)
            {
                var hint = new Label("Select an individual change to inspect it. Group labels collect related UI parts; unlabeled entries can be selected one component at a time.");
                hint.style.opacity = 0.75f;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.width = Length.Percent(100);
                operationDetail.Add(hint);
                return;
            }
            var title = new Label(selectedOperation.DisplayLabel);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginTop = 5;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.flexShrink = 1;
            title.style.width = Length.Percent(100);
            operationDetail.Add(title);
            var section = new Label("CHANGE DETAILS");
            section.style.unityFontStyleAndWeight = FontStyle.Bold;
            section.style.fontSize = 10;
            section.style.opacity = 0.72f;
            section.style.flexShrink = 0;
            operationDetail.Insert(0, section);
            var summary = new Label(selectedOperation.DisplaySummary);
            summary.style.whiteSpace = WhiteSpace.Normal;
            summary.style.marginTop = 3;
            summary.style.flexShrink = 1;
            summary.style.width = Length.Percent(100);
            operationDetail.Add(summary);
            var target = new Label("Target: " + GetTargetName(selectedOperation));
            target.style.marginTop = 5;
            target.style.opacity = 0.82f;
            target.style.whiteSpace = WhiteSpace.Normal;
            target.style.flexShrink = 1;
            target.style.width = Length.Percent(100);
            operationDetail.Add(target);
            if (selectedOperation.DependsOn.Count > 0)
            {
                var dependenciesHeader = new Label("Required first");
                dependenciesHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                dependenciesHeader.style.marginTop = 6;
                operationDetail.Add(dependenciesHeader);
                for (int i = 0; i < selectedOperation.DependsOn.Count; i++)
                {
                    string dependencyId = selectedOperation.DependsOn[i];
                    UIWPlannedOperation dependency = FindOperation(dependencyId);
                    if (dependency == null) continue;
                    string reason;
                    selectedOperation.DependencyReasons.TryGetValue(dependencyId, out reason);
                    var dependencyLabel = new Label("• " + dependency.DisplayLabel +
                        (string.IsNullOrWhiteSpace(reason) ? string.Empty : " — " + reason));
                    dependencyLabel.style.whiteSpace = WhiteSpace.Normal;
                    dependencyLabel.style.marginLeft = 8;
                    dependencyLabel.style.marginTop = 2;
                    dependencyLabel.style.flexShrink = 1;
                    dependencyLabel.style.width = Length.Percent(100);
                    operationDetail.Add(dependencyLabel);
                }
            }
            if (selectedOperation.RequiredByOperationIds.Count > 0)
            {
                var requiredByHeader = new Label("Required by");
                requiredByHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                requiredByHeader.style.marginTop = 6;
                operationDetail.Add(requiredByHeader);
                for (int i = 0; i < selectedOperation.RequiredByOperationIds.Count; i++)
                {
                    string ownerId = selectedOperation.RequiredByOperationIds[i];
                    UIWPlannedOperation owner = FindOperation(ownerId);
                    if (owner == null) continue;
                    var ownerButton = new UnityEngine.UIElements.Button(() => FocusOperation(ownerId))
                    {
                        text = owner.DisplayLabel
                    };
                    ownerButton.tooltip = "Show the change that requires this component.";
                    ownerButton.style.marginLeft = 8;
                    ownerButton.style.marginTop = 2;
                    ownerButton.style.alignSelf = Align.FlexStart;
                    operationDetail.Add(ownerButton);
                }
            }
            technicalDetailsFoldout = new Foldout { text = "Technical details", value = false };
            technicalDetailsFoldout.Add(new Label("Document element ID: " + selectedOperation.TargetId));
            technicalDetailsFoldout.Add(new Label("Operation ID: " + selectedOperation.Id));
            var rawSummary = new Label(selectedOperation.Summary);
            rawSummary.style.whiteSpace = WhiteSpace.Normal;
            technicalDetailsFoldout.Add(rawSummary);
            operationDetail.Add(technicalDetailsFoldout);
        }

        private UIWPlannedOperation FindOperation(string id)
        {
            UIWPlannedOperation operation;
            return operationsById.TryGetValue(id, out operation) ? operation : null;
        }

        private string GetTargetName(UIWPlannedOperation operation)
        {
            if (result != null && result.Document != null && result.Document.elements != null)
                for (int i = 0; i < result.Document.elements.Count; i++)
                {
                    UIWElement element = result.Document.elements[i];
                    if (element.id == operation.TargetId)
                        return string.IsNullOrWhiteSpace(element.name) ? element.type : element.name + " (" + element.type + ")";
                }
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
            return "UIWeaver validation error\nDocument: " + documentPath + "\nSchema: " + schema + "\nCode: " + diagnostic.Code +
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
