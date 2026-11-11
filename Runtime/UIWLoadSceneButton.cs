using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AZSoftStudio.UIWeaver
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UIWLoadSceneButton : MonoBehaviour
    {
        [SerializeField] private UIWSceneReference scene = new UIWSceneReference();

        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(LoadScene);
        }

        private void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(LoadScene);
        }

        private void LoadScene()
        {
            if (string.IsNullOrWhiteSpace(scene.RuntimePath))
            {
                Debug.LogError("UIWeaver scene button has no scene configured.", this);
                return;
            }

            AsyncOperation operation = scene.LoadAsync();
            if (operation == null)
                Debug.LogError("UIWeaver could not start loading scene '" + scene.AssetPath + "'. Check that it is enabled in Build Settings.", this);
        }
    }
}
