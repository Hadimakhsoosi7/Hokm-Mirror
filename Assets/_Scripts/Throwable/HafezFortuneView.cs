using TMPro;
using UnityEngine;
using System.Collections;

public class HafezFortuneView : MonoBehaviour
{
    public HafezFortuneCollection fortunes;
    public RectTransform readingPanel;
    public TMP_Text titleText;
    public TMP_Text verseText;
    public TMP_Text interpretationText;
    [Min(0f)] public float openingSeconds = 0.65f;
    [Min(0f)] public float canvasPadding = 18f;
    private int versePages = 1, interpretationPages = 1;
    private Coroutine pageRoutine;

    private float PageSeconds => ValidSeconds(fortunes != null ? fortunes.secondsPerPage : 4f, 4f);
    private int PageCount => System.Math.Max(versePages, interpretationPages);

    private static float ValidSeconds(float value, float fallback)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Max(1f, value);
    }

    public float MinimumLifetime
    {
        get
        {
            float seconds = ValidSeconds(fortunes != null ? fortunes.readingSeconds : 8f, 8f);
            return Mathf.Max(0f, openingSeconds) + Mathf.Max(seconds, PageCount * PageSeconds);
        }
    }

    public void Initialize(HafezFortuneCollection collection, string fortuneId)
    {
        if (collection != null) fortunes = collection;
        var fortune = fortunes != null ? fortunes.Find(fortuneId) : null;
        SetText(titleText, fortune != null && !string.IsNullOrWhiteSpace(fortune.title) ? fortune.title : "فال حافظ");
        SetText(verseText, fortune != null ? fortune.verse : "این فال در نسخهٔ فعلی بازی موجود نیست.");
        SetText(interpretationText, fortune != null ? fortune.interpretation : "لطفاً بازی را به‌روز کنید.");
        versePages = PreparePages(verseText);
        interpretationPages = PreparePages(interpretationText);
    }

    private static int PreparePages(TMP_Text label)
    {
        if (label == null) return 1;
        label.overflowMode = TextOverflowModes.Page;
        label.pageToDisplay = 1;
        label.ForceMeshUpdate(true, true);
        return System.Math.Max(1, label.textInfo.pageCount);
    }

    private static void SetText(TMP_Text label, string value)
    {
        if (label == null) return;
        if (label is RTLTMPro.RTLTextMeshPro rtl)
        {
            rtl.Farsi = true;
            rtl.ForceFix = true;
            rtl.PreserveNumbers = true;
            rtl.text = value ?? "";
            rtl.UpdateText();
        }
        else label.text = value ?? "";
    }

    public void OnHit()
    {
        if (pageRoutine != null) StopCoroutine(pageRoutine);
        pageRoutine = StartCoroutine(AdvancePages());
        // The large reading panel must remain on-screen even when the recipient sits at an edge.
        var canvas = GetComponentInParent<Canvas>();
        if (readingPanel == null || canvas == null || canvas.rootCanvas == null) return;
        var canvasRect = canvas.rootCanvas.transform as RectTransform;
        if (canvasRect == null) return;
        var corners = new Vector3[4];
        readingPanel.localScale = Vector3.one;
        BoundsInCanvas(readingPanel, canvasRect, corners, out Vector2 min, out Vector2 max);
        float width = max.x - min.x, height = max.y - min.y;
        float availableWidth = Mathf.Max(1f, canvasRect.rect.width - 2f * canvasPadding);
        float availableHeight = Mathf.Max(1f, canvasRect.rect.height - 2f * canvasPadding);
        float fit = Mathf.Min(1f, Mathf.Min(availableWidth / Mathf.Max(1f, width), availableHeight / Mathf.Max(1f, height)));
        readingPanel.localScale = new Vector3(fit, fit, 1f);
        BoundsInCanvas(readingPanel, canvasRect, corners, out min, out max);
        Vector3 delta = Vector3.zero;
        float left = canvasRect.rect.xMin + canvasPadding, right = canvasRect.rect.xMax - canvasPadding;
        float bottom = canvasRect.rect.yMin + canvasPadding, top = canvasRect.rect.yMax - canvasPadding;
        if (min.x < left) delta.x = left - min.x;
        else if (max.x > right) delta.x = right - max.x;
        if (min.y < bottom) delta.y = bottom - min.y;
        else if (max.y > top) delta.y = top - max.y;
        readingPanel.position += canvasRect.TransformVector(delta);
    }

    private IEnumerator AdvancePages()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, openingSeconds));
        for (int page = 2; page <= PageCount; page++)
        {
            yield return new WaitForSeconds(PageSeconds);
            if (verseText != null) verseText.pageToDisplay = System.Math.Min(page, versePages);
            if (interpretationText != null) interpretationText.pageToDisplay = System.Math.Min(page, interpretationPages);
        }
        pageRoutine = null;
    }

    private static void BoundsInCanvas(RectTransform panel, RectTransform canvas, Vector3[] corners, out Vector2 min, out Vector2 max)
    {
        panel.GetWorldCorners(corners);
        min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (var corner in corners)
        {
            Vector3 p = canvas.InverseTransformPoint(corner);
            min.x = Mathf.Min(min.x, p.x); min.y = Mathf.Min(min.y, p.y);
            max.x = Mathf.Max(max.x, p.x); max.y = Mathf.Max(max.y, p.y);
        }
    }
}
