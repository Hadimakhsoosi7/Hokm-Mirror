using RTLLocalizationStudio;
using TMPro;
using UnityEngine;

/// <summary>
/// Mirrors a layout authored for a right-to-left language when a left-to-right language is selected.
/// Texts with a LocalizedLabel keep their own alignment (use FollowLanguage there).
/// </summary>
public class LanguageMirror : MonoBehaviour
{
    [Tooltip("Rects whose horizontal position and tilt are mirrored inside their parent.")]
    [SerializeField] private RectTransform[] rects = new RectTransform[0];

    [Tooltip("Directional art to flip. Add its text child too, so the text stays readable.")]
    [SerializeField] private RectTransform[] flippedArt = new RectTransform[0];

    [Tooltip("Texts without a LocalizedLabel whose left/right alignment is swapped.")]
    [SerializeField] private TMP_Text[] texts = new TMP_Text[0];

    private bool mirrored;

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable() => Localization.LanguageChanged -= Refresh;

    private void Refresh()
    {
        LanguageStyle style = Localization.Style;
        SetMirrored(style != null && !style.rightToLeft);
    }

    public void SetMirrored(bool value)
    {
        if (mirrored == value) return;
        mirrored = value;

        foreach (RectTransform rect in rects)
        {
            if (rect == null) continue;
            Vector2 min = rect.anchorMin, max = rect.anchorMax, pivot = rect.pivot, position = rect.anchoredPosition;
            rect.anchorMin = new Vector2(1f - max.x, min.y);
            rect.anchorMax = new Vector2(1f - min.x, max.y);
            rect.pivot = new Vector2(1f - pivot.x, pivot.y);
            rect.anchoredPosition = new Vector2(-position.x, position.y);
            Vector3 angles = rect.localEulerAngles;
            rect.localEulerAngles = new Vector3(angles.x, angles.y, -angles.z);
        }

        foreach (RectTransform art in flippedArt)
        {
            if (art == null) continue;
            Vector3 scale = art.localScale;
            art.localScale = new Vector3(-scale.x, scale.y, scale.z);
        }

        foreach (TMP_Text text in texts)
        {
            if (text == null) continue;
            if (text.horizontalAlignment == HorizontalAlignmentOptions.Right) text.horizontalAlignment = HorizontalAlignmentOptions.Left;
            else if (text.horizontalAlignment == HorizontalAlignmentOptions.Left) text.horizontalAlignment = HorizontalAlignmentOptions.Right;
        }
    }
}
