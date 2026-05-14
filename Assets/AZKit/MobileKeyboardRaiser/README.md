# MobileKeyboardRaiser - Quick Integration Guide

This guide explains how to use the MobileKeyboardRaiser package to adjust UI elements when the on-screen mobile keyboard appears.

## What This Library Does

It detects the height of the on-screen keyboard (as a ratio of screen height) and allows you to reposition or resize your UI accordingly.

## How to Use

1. Add `KeyboardHeightDetector` prefab to Your Scene

Drag the `KeyboardHeightDetector` prefab into your scene.

It must exist in the active scene to detect keyboard height changes.

2. Create a Handler Script

Use the sample below or create your own MonoBehaviour to respond to height changes:

```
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
        float keyboardHeight = heightRatio * canvasScaler.referenceResolution.y;
        SetMarginBottom(containerField, keyboardHeight);
    }

    private void SetMarginBottom(RectTransform rect, float bottom)
    {
        rect.sizeDelta = new Vector2(0, -bottom);
        rect.anchoredPosition = new Vector2(0, bottom / 2);
    }
}
```

3. Hook Up References

In the Unity Inspector:
* Assign the KeyboardHeightDetector reference.
* Assign the CanvasScaler (used to convert the ratio to actual pixel height).
* Assign the RectTransform you want to move (e.g. your input field container).


## Test

Build and run the app on a mobile device (Android/iOS). Tap a UI input field and verify that the UI moves above the keyboard.

## Notes

* The detector only works on real mobile devices.
* Ensure your Canvas is set to "Shrink".
