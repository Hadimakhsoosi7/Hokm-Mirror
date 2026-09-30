using UnityEngine;

namespace Hokm.Clans
{
    // Keep the reference's 540px proportions without changing the menu's shared CanvasScaler.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class ClanPortraitLayout : MonoBehaviour
    {
        public RectTransform DesignRoot;
        public float ReferenceWidth = 1080;
        private void OnEnable() => Refresh();
        private void OnRectTransformDimensionsChange() => Refresh();
        public void Refresh()
        {
            if (DesignRoot == null) return;
            var available = ((RectTransform)transform).rect.size;
            if (available.x <= 0 || available.y <= 0) return;
            float scale = available.x / ReferenceWidth;
            DesignRoot.localScale = Vector3.one * scale;
            DesignRoot.sizeDelta = new Vector2(ReferenceWidth, available.y / scale);
            DesignRoot.anchoredPosition = Vector2.zero;
        }
    }
}
