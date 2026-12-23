using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The living eye on the peek button: it blinks, glances up at the partner's cards and winks
/// when tapped. Three static sprites are moved by code; its own canvas keeps the motion from
/// rebuilding the table's canvas.
/// </summary>
public sealed class PartnerPeekEye : MonoBehaviour
{
    // Fractions of the square artwork, measured on the sprites.
    private static readonly Vector2 EyeCenter = new Vector2(0.4928f, 0.4123f);
    private static readonly Vector2 ClosedCenter = new Vector2(0.5f, 0.4195f);
    private static readonly Vector2 GlanceOffset = new Vector2(-0.055f, 0.028f);
    private const float IrisSize = 0.343f;
    private const float ClosedSize = 1.1f;
    // The artwork is wider than tall, so it may stand out of the button a little.
    private const float ButtonScale = 1.3f;

    private const float LidSeconds = 0.09f;
    private const float BlinkHoldSeconds = 0.05f;
    private const float WinkHoldSeconds = 0.18f;
    private const float SquashedHeight = 0.35f;
    private const float GlanceSpeed = 9f;

    private RectTransform host, open, iris;
    private Image closed;
    private float blinkTime = -1f, blinkHold;
    private float nextBlink, nextGlance;
    private Vector2 look, lookTarget;

    public static PartnerPeekEye Create(Transform button, PartnerPeekArt art)
    {
        var root = new GameObject("Eye", typeof(RectTransform), typeof(Canvas), typeof(AspectRatioFitter));
        root.layer = button.gameObject.layer;
        root.transform.SetParent(button, false);
        root.transform.localScale = Vector3.one * ButtonScale;
        var fitter = root.GetComponent<AspectRatioFitter>();
        fitter.aspectRatio = 1f;
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        var eye = root.AddComponent<PartnerPeekEye>();
        eye.host = (RectTransform)root.transform;
        eye.open = CreateLayer("Open", eye.host, art.eyeOpen, EyeCenter, Vector2.zero, Vector2.one);
        Vector2 half = Vector2.one * (IrisSize * 0.5f);
        eye.iris = CreateLayer("Iris", eye.open, art.eyeIris, Vector2.one * 0.5f, EyeCenter - half, EyeCenter + half);
        Vector2 corner = EyeCenter - ClosedCenter * ClosedSize;
        eye.closed = CreateLayer("Closed", eye.host, art.eyeClosed, ClosedCenter,
            corner, corner + Vector2.one * ClosedSize).GetComponent<Image>();
        eye.closed.enabled = false;
        return eye;
    }

    public void Wink() => StartBlink(WinkHoldSeconds);

    private void OnEnable()
    {
        blinkTime = -1f;
        look = lookTarget = Vector2.zero;
        nextBlink = Time.unscaledTime + Random.Range(1.6f, 2.6f);
        nextGlance = Time.unscaledTime + 0.7f;
        if (open == null) return;
        SetLid(0f);
        iris.anchoredPosition = Vector2.zero;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        if (blinkTime < 0f && now >= nextBlink) StartBlink(BlinkHoldSeconds);
        if (blinkTime >= 0f) UpdateBlink(delta);

        if (now >= nextGlance)
        {
            bool glance = lookTarget == Vector2.zero;
            lookTarget = glance ? GlanceOffset : Vector2.zero;
            nextGlance = now + (glance ? Random.Range(0.9f, 1.4f) : Random.Range(1.6f, 3f));
        }
        if (look == lookTarget) return;
        look = Vector2.Lerp(look, lookTarget, 1f - Mathf.Exp(-GlanceSpeed * delta));
        if ((look - lookTarget).sqrMagnitude < 0.000001f) look = lookTarget;
        iris.anchoredPosition = look * host.rect.width;
    }

    private void StartBlink(float hold)
    {
        blinkTime = 0f;
        blinkHold = hold;
        nextBlink = Time.unscaledTime + Random.Range(2.5f, 4.5f);
    }

    private void UpdateBlink(float delta)
    {
        blinkTime += delta;
        float reopenAt = LidSeconds + blinkHold;
        if (blinkTime >= reopenAt + LidSeconds)
        {
            blinkTime = -1f;
            SetLid(0f);
        }
        else if (blinkTime >= reopenAt) SetLid(1f - (blinkTime - reopenAt) / LidSeconds);
        else SetLid(Mathf.Min(1f, blinkTime / LidSeconds));
    }

    // 0 is open, 1 is shut. The squashed open eye is swapped for the closed one at the end.
    private void SetLid(float amount)
    {
        bool shut = amount >= 1f;
        if (closed.enabled != shut)
        {
            closed.enabled = shut;
            open.gameObject.SetActive(!shut);
        }
        open.localScale = new Vector3(1f, Mathf.Lerp(1f, SquashedHeight, amount), 1f);
    }

    private static RectTransform CreateLayer(string name, Transform parent, Sprite sprite, Vector2 pivot, Vector2 anchorMin, Vector2 anchorMax)
    {
        var layer = new GameObject(name, typeof(RectTransform), typeof(Image));
        layer.layer = parent.gameObject.layer;
        var rect = (RectTransform)layer.transform;
        rect.SetParent(parent, false);
        rect.pivot = pivot;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = layer.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return rect;
    }
}
