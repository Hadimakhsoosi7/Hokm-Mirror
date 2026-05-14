using System;
using UnityEngine;
using UnityEngine.UI;

namespace AZKit.MobileKeyboardRaiser.Sample
{
    public class KeyboardHeightDetectorSample : MonoBehaviour
    {
        [SerializeField] private KeyboardHeightDetector keyboardHeightDetector;
        [SerializeField] private CanvasScaler canvasScaler;
        [SerializeField] private RectTransform containerField;
        private void OnEnable()
        {
            keyboardHeightDetector.OnKeyboardHeightChanged += OnKeyboardHeightChanged;
        }

        private void OnDisable()
        {
            keyboardHeightDetector.OnKeyboardHeightChanged -= OnKeyboardHeightChanged;
        }

        private void OnKeyboardHeightChanged(float heightRatio)
        {
            var keyboardHeight = heightRatio * canvasScaler.referenceResolution.y;
            SetMarginBottom(containerField, keyboardHeight);
        }
    
        private void SetMarginBottom(RectTransform rect, float bottom)
        {
            rect.sizeDelta = new Vector2(0, -bottom);
            rect.anchoredPosition = new Vector2(0, bottom / 2);
        }
    }
}
