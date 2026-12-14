using UnityEngine;

// Position both menu composers in canvas units, independent of portrait scaling.
public static class ChatComposerLayout
{
    private static readonly Vector3[] corners = new Vector3[4];

    public static void Place(RectTransform composer, RectTransform scroll, RectTransform navigation,
        Canvas canvas, float keyboardHeight, float restBottom)
    {
        if (composer == null || canvas == null) return;
        var view = composer.GetComponent<ChatComposerView>();
        if (view != null) keyboardHeight = Mathf.Max(keyboardHeight, view.CustomKeyboardHeight);
        var canvasRect = (RectTransform)canvas.transform;
        float gap = canvasRect.rect.width / 1080f * 20f;
        float target = keyboardHeight > 0 ? canvasRect.rect.yMin + keyboardHeight + gap
            : navigation != null ? Bounds(canvasRect, navigation).max.y + gap : restBottom;
        if (navigation == null)
        {
            var rootCanvas = canvas.rootCanvas;
            var camera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,
                new Vector2(Screen.safeArea.center.x, Screen.safeArea.yMin), camera, out var safeBottom))
                target = Mathf.Max(target, safeBottom.y + gap);
        }
        float delta = target - Bounds(canvasRect, composer).min.y;
        if (Mathf.Abs(delta) < .1f) return;
        Vector3 movement = canvasRect.TransformVector(new Vector3(0, delta, 0));
        composer.anchoredPosition += (Vector2)composer.parent.InverseTransformVector(movement);
        if (scroll != null) scroll.offsetMin += new Vector2(0, scroll.parent.InverseTransformVector(movement).y);
    }

    public static Bounds Bounds(RectTransform relativeTo, RectTransform rect)
    {
        rect.GetWorldCorners(corners);
        var bounds = new Bounds(relativeTo.InverseTransformPoint(corners[0]), Vector3.zero);
        for (int i = 1; i < corners.Length; i++) bounds.Encapsulate(relativeTo.InverseTransformPoint(corners[i]));
        return bounds;
    }

    public static float KeyboardHeight(Canvas canvas, int pixels)
    {
        return pixels > 0 && Screen.height > 0 ? pixels * UMI.MobileInput.GetScreenScale() / Screen.height * ((RectTransform)canvas.transform).rect.height : 0;
    }
}
