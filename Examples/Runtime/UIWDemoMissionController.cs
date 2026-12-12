using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AZSoftStudio.UIWeaver.Examples
{
    /// <summary>
    /// Example user-authored behavior configured entirely from a schema 4 UIW document.
    /// It switches responsive UI pages, drives a modal, updates a layout from controls,
    /// and reports whether the open Scene has an EventSystem.
    /// </summary>
    public sealed class UIWDemoMissionController : MonoBehaviour
    {
        [Header("Pages")]
        [SerializeField] private GameObject dashboardPage;
        [SerializeField] private GameObject systemsPage;
        [SerializeField] private GameObject objectivesPage;
        [SerializeField] private Text pageTitle;

        [Header("Interaction")]
        [SerializeField] private GameObject deploymentDialog;
        [SerializeField] private CanvasGroup deploymentDialogGroup;
        [SerializeField] private GameObject toastPanel;
        [SerializeField] private Text toastText;
        [SerializeField] private Text statusText;
        [SerializeField] private Text densityText;
        [SerializeField] private VerticalLayoutGroup objectivesLayout;
        [SerializeField] private Image accentImage;
        [SerializeField] private EventSystem sceneEventSystem;

        private int accentIndex;
        private static readonly Color[] AccentColors =
        {
            new Color(0.18f, 0.66f, 0.88f, 1f),
            new Color(0.26f, 0.72f, 0.55f, 1f),
            new Color(0.82f, 0.54f, 0.24f, 1f),
            new Color(0.64f, 0.42f, 0.82f, 1f)
        };

        private void Start()
        {
            if (statusText == null) return;
            bool eventSystemAvailable = sceneEventSystem != null || EventSystem.current != null;
            statusText.text = eventSystemAvailable
                ? "SYSTEM ONLINE  •  EventSystem detected"
                : "INPUT NOT CONFIGURED  •  Add your project's EventSystem and input module";
        }

        public void ShowDashboard()
        {
            SetPage(dashboardPage, "MISSION OVERVIEW");
        }

        public void ShowSystems()
        {
            SetPage(systemsPage, "SYSTEMS & DISPLAY");
        }

        public void ShowObjectives()
        {
            SetPage(objectivesPage, "ACTIVE OBJECTIVES");
        }

        public void OpenDeploymentDialog()
        {
            if (deploymentDialog != null) deploymentDialog.SetActive(true);
            if (deploymentDialogGroup != null)
            {
                deploymentDialogGroup.alpha = 1f;
                deploymentDialogGroup.interactable = true;
                deploymentDialogGroup.blocksRaycasts = true;
            }
        }

        public void CancelDeployment()
        {
            if (deploymentDialog != null) deploymentDialog.SetActive(false);
            SetStatus("DEPLOYMENT CANCELLED");
        }

        public void ConfirmDeployment()
        {
            if (deploymentDialog != null) deploymentDialog.SetActive(false);
            SetStatus("MISSION DEPLOYED  •  SIMULATION MODE");
            ShowToast("Launch sequence simulated successfully.");
        }

        public void ShowSystemsNotice()
        {
            ShowToast("All mission systems are operating within nominal limits.");
        }

        public void HideToast()
        {
            if (toastPanel != null) toastPanel.SetActive(false);
        }

        public void SetCompactMode(bool compact)
        {
            if (objectivesLayout != null) objectivesLayout.spacing = compact ? 5f : 13f;
            SetStatus(compact ? "COMPACT DENSITY ENABLED" : "COMFORTABLE DENSITY ENABLED");
        }

        public void SetDensity(float value)
        {
            float density = Mathf.Clamp01(value);
            if (objectivesLayout != null) objectivesLayout.spacing = Mathf.Lerp(15f, 4f, density);
            if (densityText != null) densityText.text = "DENSITY  " + Mathf.RoundToInt(density * 100f) + "%";
        }

        public void CycleAccent()
        {
            if (accentImage == null) return;
            accentIndex = (accentIndex + 1) % AccentColors.Length;
            accentImage.color = AccentColors[accentIndex];
            SetStatus("ACCENT PRESET " + (accentIndex + 1) + " SELECTED");
        }

        private void SetPage(GameObject selectedPage, string title)
        {
            if (dashboardPage != null) dashboardPage.SetActive(selectedPage == dashboardPage);
            if (systemsPage != null) systemsPage.SetActive(selectedPage == systemsPage);
            if (objectivesPage != null) objectivesPage.SetActive(selectedPage == objectivesPage);
            if (pageTitle != null) pageTitle.text = title;
        }

        private void ShowToast(string message)
        {
            if (toastText != null) toastText.text = message;
            if (toastPanel != null) toastPanel.SetActive(true);
        }

        private void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }
    }
}
