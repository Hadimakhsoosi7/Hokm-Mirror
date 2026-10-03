using UnityEngine;
namespace Avrin.Localization
{
    [AddComponentMenu("Avrin/Localization/Localized Layout")]
    public sealed class LocalizedLayout : MonoBehaviour
    {
        [Tooltip("Explicit children to reorder. Leave empty to preserve order.")]
        public Transform[] children = new Transform[0];
        [Tooltip("Optional arrow/icon to mirror. Do not assign a whole Canvas.")]
        public RectTransform directionalIcon;
        public bool originalIsRightToLeft = true;
        private int[] indices;
        private Vector3 scale;
        private void Awake()
        {
            indices = new int[children.Length];
            for (int i = 0; i < children.Length; i++) indices[i] = children[i] ? children[i].GetSiblingIndex() : -1;
            if (directionalIcon) scale = directionalIcon.localScale;
        }
        private void OnEnable() { Localization.LanguageChanged += Refresh; Refresh(); }
        private void OnDisable() => Localization.LanguageChanged -= Refresh;
        private void Refresh()
        {
            bool rtl = Localization.Style != null && Localization.Style.rightToLeft;
            bool reverse = rtl != originalIsRightToLeft;
            if (indices != null)
                for (int i = 0; i < children.Length; i++)
                {
                    int source = reverse ? children.Length - 1 - i : i;
                    if (children[source] && indices[i] >= 0) children[source].SetSiblingIndex(indices[i]);
                }
            if (directionalIcon) directionalIcon.localScale = new Vector3(scale.x * (reverse ? -1 : 1), scale.y, scale.z);
        }
    }
}
