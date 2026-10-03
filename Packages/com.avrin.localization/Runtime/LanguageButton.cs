using UnityEngine;
namespace Avrin.Localization
{
    [AddComponentMenu("Avrin/Localization/Language Button")]
    public sealed class LanguageButton : MonoBehaviour
    {
        public string language = "fa";
        public void SelectLanguage() => Localization.SetLanguage(language);
    }
}
