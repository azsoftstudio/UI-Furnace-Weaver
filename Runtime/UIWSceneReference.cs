using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AZSoftStudio.UIWeaver
{
    [Serializable]
    public sealed class UIWSceneReference
    {
        [SerializeField] private string scenePath = string.Empty;

        public string AssetPath { get { return scenePath; } }

        public string RuntimePath
        {
            get
            {
                if (string.IsNullOrEmpty(scenePath)) return string.Empty;
                return scenePath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                    ? scenePath.Substring(0, scenePath.Length - 6)
                    : scenePath;
            }
        }

        public AsyncOperation LoadAsync()
        {
            if (string.IsNullOrEmpty(RuntimePath))
            {
                Debug.LogError("UIWeaver scene reference is empty.");
                return null;
            }
            return SceneManager.LoadSceneAsync(RuntimePath);
        }
    }
}
