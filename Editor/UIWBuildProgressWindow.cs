using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AZSoftStudio.UIWeaver.Editor
{
    internal sealed class UIWBuildProgressWindow : EditorWindow
    {
        private static readonly List<UIWBuildStep> Steps = new List<UIWBuildStep>();
        private static Scene TargetScene;
        private static string TargetDocumentPath;
        private static int UndoGroup;
        private static int Completed;
        private static bool CancelRequested;
        private static bool Running;
        private static Action<bool, string> CompletionCallback;
        private static UIWBuildProgressWindow ActiveWindow;

        private ProgressBar progressBar;
        private Label progressStatus;
        private Label currentOperation;
        private Label resultLabel;
        private UnityEngine.UIElements.Button cancelButton;
        private UnityEngine.UIElements.Button copyResultButton;
        private string resultForClipboard;
        private VisualElement actionRow;
        private IVisualElementScheduledItem successCloseSchedule;

        internal static bool IsRunning { get { return Running; } }

        internal static void StartBuild(List<UIWBuildStep> steps, Scene targetScene, string documentPath, Action<bool, string> completionCallback)
        {
            if (Running) return;
            if (steps == null || steps.Count == 0)
            {
                completionCallback?.Invoke(false, "Build could not start because there are no valid scene operations.");
                return;
            }
            Steps.Clear();
            try
            {
                Steps.AddRange(steps);
                TargetScene = targetScene;
                TargetDocumentPath = documentPath;
                Completed = 0;
                CancelRequested = false;
                CompletionCallback = completionCallback;
                Undo.IncrementCurrentGroup();
                UndoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Build UIWeaver UI");

                UIWBuildProgressWindow window = GetWindow<UIWBuildProgressWindow>(true, "Building UI", true);
                window.successCloseSchedule?.Pause();
                window.successCloseSchedule = null;
                ActiveWindow = window;
                window.minSize = new Vector2(360, 145);
                window.maxSize = new Vector2(760, 145);
                window.ShowUtility();
                window.Refresh();
                Running = true;
                EditorApplication.update += Tick;
            }
            catch (Exception exception)
            {
                EditorApplication.update -= Tick;
                Running = false;
                CancelRequested = false;
                Steps.Clear();
                if (ActiveWindow != null) ActiveWindow.Close();
                ActiveWindow = null;
                Action<bool, string> callback = CompletionCallback;
                CompletionCallback = null;
                if (callback != null)
                {
                    try { callback(false, "Build could not start (" + exception.GetType().Name + "): " + exception.Message); }
                    catch (Exception callbackException) { Debug.LogException(callbackException); }
                }
            }
        }

        public void CreateGUI()
        {
            rootVisualElement.style.paddingLeft = 12;
            rootVisualElement.style.paddingRight = 12;
            rootVisualElement.style.paddingTop = 10;
            rootVisualElement.style.paddingBottom = 10;

            var heading = new Label("Applying reviewed UI changes");
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            rootVisualElement.Add(heading);
            currentOperation = new Label();
            currentOperation.style.marginTop = 6;
            currentOperation.style.whiteSpace = WhiteSpace.Normal;
            rootVisualElement.Add(currentOperation);
            progressBar = new ProgressBar { title = "Build progress" };
            progressBar.lowValue = 0;
            progressBar.highValue = Math.Max(1, Steps.Count);
            progressBar.style.marginTop = 6;
            rootVisualElement.Add(progressBar);
            progressStatus = new Label();
            progressStatus.style.fontSize = 11;
            rootVisualElement.Add(progressStatus);
            resultLabel = new Label();
            resultLabel.style.whiteSpace = WhiteSpace.Normal;
            rootVisualElement.Add(resultLabel);
            copyResultButton = new UnityEngine.UIElements.Button(CopyResult) { text = "Copy build log" };
            copyResultButton.style.display = DisplayStyle.None;
            actionRow = new VisualElement();
            actionRow.style.flexDirection = FlexDirection.Row;
            actionRow.style.justifyContent = Justify.FlexEnd;
            actionRow.style.marginTop = 6;
            actionRow.Add(copyResultButton);
            cancelButton = new UnityEngine.UIElements.Button(RequestCancel) { text = "Cancel" };
            cancelButton.style.marginLeft = 4;
            actionRow.Add(cancelButton);
            rootVisualElement.Add(actionRow);
            Refresh();
        }

        private void OnDisable()
        {
            if (Running && ActiveWindow == this) CancelRequested = true;
        }

        private static void Tick()
        {
            if (!Running) return;
            UIWBuildProgressWindow window = ActiveWindow;
            if (EditorApplication.isPlayingOrWillChangePlaymode || !TargetScene.IsValid() || !TargetScene.isLoaded ||
                SceneManager.GetActiveScene() != TargetScene)
            {
                Finish(window, false, "Build stopped because Play Mode started or the target scene changed. All changes from this build were undone.", true);
                return;
            }
            if (CancelRequested)
            {
                Finish(window, false, "Build cancelled. All changes from this build were undone.", true);
                return;
            }
            if (Completed >= Steps.Count)
            {
                try
                {
                    Undo.CollapseUndoOperations(UndoGroup);
                    if (TargetScene.IsValid() && TargetScene.isLoaded) EditorSceneManager.MarkSceneDirty(TargetScene);
                    Finish(window, true, "Build complete. " + Completed + " work steps applied; the scene has not been saved.", false);
                }
                catch (Exception exception)
                {
                    Finish(window, false, "Build could not finalize the Undo transaction. " + exception.GetType().Name + ": " + exception.Message +
                        " All changes from this build were undone.", true);
                }
                return;
            }

            UIWBuildStep step = Steps[Completed];
            if (step == null || step.Apply == null)
            {
                Finish(window, false, "Build stopped because a planned operation is missing. All changes from this build were undone.", true);
                return;
            }
            try
            {
                if (window != null) window.SetCurrent(step.DisplayName);
                step.Apply();
                Completed++;
                if (window != null) window.SetProgress(Completed, Steps.Count);
            }
            catch (Exception exception)
            {
                string detail = "Build failed while applying '" + step.DisplayName + "'. " + exception.GetType().Name + ": " + exception.Message +
                    " All changes from this build were undone.";
                Finish(window, false, detail, true);
            }
        }

        private void RequestCancel()
        {
            CancelRequested = true;
            if (cancelButton != null)
            {
                cancelButton.SetEnabled(false);
                cancelButton.text = "Cancelling…";
            }
            if (currentOperation != null) currentOperation.text = "Cancellation requested. Finishing the current Unity operation safely…";
        }

        private void SetCurrent(string value)
        {
            if (currentOperation != null) currentOperation.text = value;
        }

        private void SetProgress(int completed, int total)
        {
            if (progressBar == null) return;
            progressBar.highValue = Math.Max(1, total);
            progressBar.value = completed;
            progressBar.title = "Build progress";
            if (progressStatus != null)
            {
                int percent = total <= 0 ? 100 : Mathf.Clamp(Mathf.RoundToInt(completed * 100f / total), 0, 100);
                progressStatus.text = percent + "% complete  ·  " + completed + " / " + total + " build steps";
            }
        }

        private void Refresh()
        {
            resultForClipboard = null;
            if (resultLabel != null) resultLabel.text = string.Empty;
            if (copyResultButton != null) copyResultButton.style.display = DisplayStyle.None;
            SetProgress(Completed, Steps.Count);
            if (currentOperation != null && Completed < Steps.Count) currentOperation.text = Steps[Completed].DisplayName;
        }

        private static void Finish(UIWBuildProgressWindow window, bool success, string message, bool rollback)
        {
            int totalSteps = Steps.Count;
            EditorApplication.update -= Tick;
            if (rollback)
            {
                try { Undo.RevertAllDownToGroup(UndoGroup); }
                catch (Exception exception)
                {
                    success = false;
                    message += " Unity could not confirm Undo rollback (" + exception.GetType().Name + "). Check the scene and Undo history before continuing.";
                }
            }
            Running = false;
            CancelRequested = false;
            string scenePath = TargetScene.IsValid() ? TargetScene.path : "(unavailable)";
            TargetDocumentPath = TargetDocumentPath ?? "(unknown)";
            Steps.Clear();
            Action<bool, string> callback = CompletionCallback;
            CompletionCallback = null;
            ActiveWindow = null;
            if (callback != null)
            {
                try { callback(success, message); }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            if (window != null)
            {
                window.SetCurrent(success ? "Finished" : "Stopped");
                if (window.progressBar != null && success) window.SetProgress(totalSteps, totalSteps);
                if (window.resultLabel != null) window.resultLabel.text = message;
                window.resultForClipboard = "UIWeaver build log\nStatus: " + (success ? "Success" : "Stopped with an issue") +
                    "\nUnity: " + Application.unityVersion + "\nDocument: " + TargetDocumentPath + "\nScene: " + scenePath + "\nCompleted steps: " + Completed + " / " + totalSteps +
                    "\nMessage: " + message + "\n";
                if (window.copyResultButton != null)
                {
                    window.copyResultButton.text = "Copy build log";
                    window.copyResultButton.style.display = DisplayStyle.Flex;
                }
                if (window.cancelButton != null)
                {
                    window.cancelButton.text = "Close";
                    window.cancelButton.SetEnabled(true);
                    window.cancelButton.clicked -= window.RequestCancel;
                    window.cancelButton.clicked += window.Close;
                }
                window.minSize = new Vector2(360, 190);
                window.maxSize = new Vector2(760, 190);
                if (success && window.rootVisualElement != null)
                {
                    window.successCloseSchedule?.Pause();
                    window.successCloseSchedule = window.rootVisualElement.schedule.Execute(window.Close).StartingIn(1200);
                }
            }
        }

        private void CopyResult()
        {
            if (string.IsNullOrWhiteSpace(resultForClipboard)) return;
            EditorGUIUtility.systemCopyBuffer = resultForClipboard;
            if (copyResultButton != null) copyResultButton.text = "Copied";
        }
    }

    internal sealed class UIWBuildStep
    {
        internal string DisplayName;
        internal Action Apply;
    }
}
