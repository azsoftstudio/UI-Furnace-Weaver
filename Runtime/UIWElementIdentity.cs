using UnityEngine;

namespace AZSoftStudio.UIWeaver
{
    [DisallowMultipleComponent]
    public sealed class UIWElementIdentity : MonoBehaviour
    {
        [SerializeField] private string id;

        public string Id
        {
            get { return id; }
            set { id = value; }
        }
    }
}
