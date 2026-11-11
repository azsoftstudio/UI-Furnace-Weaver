using UnityEngine;
using UnityEngine.UI;

namespace AZSoftStudio.UIWeaver.Examples
{
    /// <summary>
    /// Example user-authored behaviour configured by a UIW document.
    /// Attach this to a generated Button and set its serialized fields in JSON.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class UIWDemoActionButton : MonoBehaviour
    {
        [SerializeField] private string activatedLabel = "Activated";
        [SerializeField] private Color activatedColor = new Color(0.12f, 0.72f, 0.55f, 1f);
        [SerializeField] private bool disableAfterClick = false;

        private Button button;
        private Text label;
        private Image background;

        private void Awake()
        {
            button = GetComponent<Button>();
            label = GetComponentInChildren<Text>();
            background = button.targetGraphic as Image;
        }

        private void OnEnable()
        {
            if (button == null) button = GetComponent<Button>();
            button.onClick.AddListener(HandleClick);
        }

        private void OnDisable()
        {
            if (button != null) button.onClick.RemoveListener(HandleClick);
        }

        private void HandleClick()
        {
            if (label == null) label = GetComponentInChildren<Text>();
            if (background == null && button != null) background = button.targetGraphic as Image;
            if (label != null) label.text = activatedLabel;
            if (background != null) background.color = activatedColor;
            if (disableAfterClick && button != null) button.interactable = false;
        }
    }
}
