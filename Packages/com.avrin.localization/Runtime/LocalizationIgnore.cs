using UnityEngine;
namespace Avrin.Localization
{
    [DisallowMultipleComponent, AddComponentMenu("Avrin/Localization/Ignore Localization")]
    public sealed class LocalizationIgnore : MonoBehaviour
    {
        public bool includeChildren;
        public string reason = "User content or dynamic data";
    }
}
