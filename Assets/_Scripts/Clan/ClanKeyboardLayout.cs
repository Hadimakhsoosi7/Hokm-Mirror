using System;
using AZKit.MobileKeyboardRaiser;
using UnityEngine;

namespace Hokm.Clans
{
    public sealed class ClanKeyboardLayout : IDisposable
    {
        private readonly RectTransform root;
        private readonly KeyboardHeightDetector detector;
        private readonly Canvas canvas;
        private readonly Vector2 originalMinimum;
        private float heightRatio;
        public ClanKeyboardLayout(RectTransform root, KeyboardHeightDetector detector)
        {
            this.root = root; this.detector = detector;
            canvas = root.GetComponentInParent<Canvas>(); originalMinimum = root.offsetMin;
            if (detector != null) detector.OnKeyboardHeightChanged += Changed;
        }
        private void Changed(float value) => heightRatio = Mathf.Clamp01(value);
        public void Update(bool foreground)
        {
            if (root == null || canvas == null) return;
            float keyboard = foreground ? heightRatio * ((RectTransform)canvas.transform).rect.height : 0;
            float bottom = Mathf.Max(originalMinimum.y, keyboard + (keyboard > 0 ? 16 : 0));
            if (!Mathf.Approximately(root.offsetMin.y, bottom)) root.offsetMin = new Vector2(originalMinimum.x, bottom);
        }
        public void Dispose()
        {
            if (detector != null) detector.OnKeyboardHeightChanged -= Changed;
            if (root != null) root.offsetMin = originalMinimum;
        }
    }
}
