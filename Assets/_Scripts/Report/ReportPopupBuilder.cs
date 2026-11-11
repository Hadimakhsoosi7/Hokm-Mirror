using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the default ReportReasonPopup layout. The editor menu saves it as a prefab for design;
/// at runtime it is only a fallback when that prefab is missing.
/// </summary>
public static class ReportPopupBuilder
{
    public static readonly string[] PresetReasons = { "فحاشی و توهین", "محتوای نامناسب", "تبلیغات و اسپم", "تقلب در بازی" };

    private static readonly Color Dim = new Color(0, 0, 0, .65f);
    private static readonly Color PanelColor = new Color(.11f, .15f, .22f, 1);
    private static readonly Color Surface = new Color(.17f, .22f, .31f, 1);
    private static readonly Color Accent = new Color(.86f, .27f, .27f, 1);
    private static readonly Color Muted = new Color(.32f, .37f, .46f, 1);
    private static readonly Color TextColor = new Color(.93f, .95f, .98f, 1);

    /// <summary>Returns the popup with its root inactive; activate it to initialize.</summary>
    public static ReportReasonPopup Build(TMP_FontAsset font)
    {
        if (font == null) font = FindSceneFont();

        var root = new GameObject("ReportReasonPopup", typeof(RectTransform));
        // Inactive while building: ReportReasonPopup.Awake must run after its fields are assigned.
        root.SetActive(false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 600; // Above menus, profile and chat.
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(2532, 1170); // Same as the game's canvases.
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
        var popup = root.AddComponent<ReportReasonPopup>();

        var window = Rect("Window", root.transform); Stretch(window);
        window.gameObject.AddComponent<CanvasGroup>();
        popup.Window = window.gameObject;

        var dim = Rect("Background", window); Stretch(dim);
        var dimImage = dim.gameObject.AddComponent<Image>(); dimImage.color = Dim;
        popup.BackgroundButton = dim.gameObject.AddComponent<Button>();
        popup.BackgroundButton.targetGraphic = dimImage;
        popup.BackgroundButton.transition = Selectable.Transition.None;

        var panel = Rect("Panel", window);
        Place(panel, 0, 0, 1240, 880);
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        popup.TitleText = MakeText(panel, "Title", "گزارش تخلف", font, 54, 0, 360, 1120, 80);
        popup.TitleText.alignment = TextAlignmentOptions.Center;
        MakeText(panel, "Hint", "دلیل گزارش را انتخاب کنید یا بنویسید:", font, 34, 0, 280, 1120, 56);

        var presets = Rect("PresetReasons", panel);
        Place(presets, 0, 165, 1120, 190);
        var grid = presets.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(550, 85); grid.spacing = new Vector2(20, 20);
        grid.startCorner = GridLayoutGroup.Corner.UpperRight;
        grid.childAlignment = TextAnchor.MiddleCenter;
        popup.PresetReasonButtons = new Button[PresetReasons.Length];
        for (int i = 0; i < PresetReasons.Length; i++)
            popup.PresetReasonButtons[i] = MakeButton(presets, "Preset_" + i, PresetReasons[i], font, 32, Surface);

        popup.ReasonInput = MakeInput(panel, font);
        Place((RectTransform)popup.ReasonInput.transform, 0, -40, 1120, 190);

        popup.StatusText = MakeText(panel, "Status", "", font, 32, 0, -175, 1120, 50);
        popup.StatusText.alignment = TextAlignmentOptions.Center;
        popup.StatusText.color = new Color(1, .82f, .45f, 1);
        popup.StatusText.gameObject.SetActive(false);

        popup.SubmitButton = MakeButton(panel, "SubmitButton", "ارسال گزارش", font, 38, Accent);
        Place((RectTransform)popup.SubmitButton.transform, 290, -330, 520, 110);
        popup.CancelButton = MakeButton(panel, "CancelButton", "انصراف", font, 38, Muted);
        Place((RectTransform)popup.CancelButton.transform, -290, -330, 520, 110);

        return popup;
    }

    // Use the game's Persian font when building at runtime without the designed prefab.
    private static TMP_FontAsset FindSceneFont()
    {
        var rtl = Object.FindAnyObjectByType<RTLTextMeshPro>(FindObjectsInactive.Include);
        return rtl != null && rtl.font != null ? rtl.font : TMP_Settings.defaultFontAsset;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static RTLTextMeshPro MakeLabel(Transform parent, string name, string text, TMP_FontAsset font, int size)
    {
        var rect = Rect(name, parent);
        var label = rect.gameObject.AddComponent<RTLTextMeshPro>();
        if (font != null) label.font = font;
        label.Farsi = true; label.PreserveNumbers = true; label.richText = false;
        label.fontSize = size; label.color = TextColor; label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Right;
        label.text = text;
        return label;
    }

    private static RTLTextMeshPro MakeText(Transform parent, string name, string text, TMP_FontAsset font, int size,
        float x, float y, float width, float height)
    {
        var label = MakeLabel(parent, name, text, font, size);
        Place(label.rectTransform, x, y, width, height);
        return label;
    }

    private static Button MakeButton(Transform parent, string name, string text, TMP_FontAsset font, int size, Color color)
    {
        var rect = Rect(name, parent);
        var image = rect.gameObject.AddComponent<Image>(); image.color = color;
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        var colors = button.colors; colors.disabledColor = new Color(.6f, .6f, .6f, .5f); button.colors = colors;
        var label = MakeLabel(rect, "Label", text, font, size);
        Stretch(label.rectTransform);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static TMP_InputField MakeInput(Transform parent, TMP_FontAsset font)
    {
        var root = Rect("ReasonInput", parent);
        var image = root.gameObject.AddComponent<Image>(); image.color = Surface;
        var viewport = Rect("TextArea", root); Stretch(viewport);
        viewport.offsetMin = new Vector2(20, 12); viewport.offsetMax = new Vector2(-20, -12);
        viewport.gameObject.AddComponent<RectMask2D>();

        var text = MakeLabel(viewport, "Text", "", font, 34);
        Stretch(text.rectTransform);
        text.alignment = TextAlignmentOptions.TopRight;
        var placeholder = MakeLabel(viewport, "Placeholder", "دلیل گزارش را اینجا بنویسید...", font, 32);
        Stretch(placeholder.rectTransform);
        placeholder.alignment = TextAlignmentOptions.TopRight;
        placeholder.color = new Color(.62f, .68f, .77f, 1);

        var field = root.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = image; field.textViewport = viewport;
        field.textComponent = text; field.placeholder = placeholder;
        field.lineType = TMP_InputField.LineType.MultiLineSubmit;
        field.richText = false;
        field.characterLimit = 0; // See ReportReasonPopup.Awake.
        return field;
    }
}
