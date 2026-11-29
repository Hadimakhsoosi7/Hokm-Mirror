using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Reveals the palace only after deliberate input beyond the details' bottom edge.</summary>
[AddComponentMenu("UI/Profile Details Scroll Rect")]
public sealed class ProfileDetailsScrollRect : ScrollRect
{
    [SerializeField] private ProfilePalaceDrawer palaceDrawer;
    [SerializeField, Range(0.02f, 0.2f)] private float extraDragFraction = 0.06f;
    [SerializeField, Min(0.1f)] private float extraWheelDelta = 0.7f;
    [SerializeField, Min(0.1f)] private float wheelResetDelay = 0.4f;

    private readonly Vector3[] corners = new Vector3[4];
    private bool tracking;
    private bool revealedDuringDrag;
    private int pointerId;
    private Vector2 lastPoint;
    private float extraDrag;
    private float extraWheel;
    private float lastWheelTime;

    private RectTransform View => viewport != null ? viewport : (RectTransform)transform;
    private bool CanReveal => vertical && palaceDrawer != null && palaceDrawer.isActiveAndEnabled
        && !palaceDrawer.IsOpen && palaceDrawer.OpenFraction <= 0.001f;

    protected override void OnDisable()
    {
        tracking = revealedDuringDrag = false;
        extraDrag = extraWheel = 0f;
        base.OnDisable();
    }

    public override void OnBeginDrag(PointerEventData data)
    {
        if (palaceDrawer != null && (palaceDrawer.IsOpen || palaceDrawer.OpenFraction > 0.001f))
            return;
        base.OnBeginDrag(data);
        tracking = false;
        revealedDuringDrag = false;
        extraDrag = extraWheel = 0f;
        if (!IsActive() || !CanReveal || content == null
            || data.button != PointerEventData.InputButton.Left)
            return;
        tracking = RectTransformUtility.ScreenPointToLocalPointInRectangle(
            View, data.position, data.pressEventCamera, out lastPoint);
        pointerId = data.pointerId;
    }

    public override void OnDrag(PointerEventData data)
    {
        if (revealedDuringDrag || (tracking && data.pointerId != pointerId)) return;
        float gap = content != null ? BottomGap() : float.PositiveInfinity;
        base.OnDrag(data);
        if (!tracking || !CanReveal || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            View, data.position, data.pressEventCamera, out Vector2 point))
            return;

        float delta = point.y - lastPoint.y;
        lastPoint = point;
        // Count only the part of the finger's movement beyond the remaining scroll distance.
        if (delta <= 0f)
            extraDrag = 0f;
        else if (BottomGap() <= 0.5f)
            extraDrag += Mathf.Max(0f, delta - gap);
        else
            extraDrag = 0f;

        if (extraDrag < Mathf.Max(24f, View.rect.height * extraDragFraction)) return;
        revealedDuringDrag = true;
        tracking = false;
        base.OnEndDrag(data);
        data.eligibleForClick = false;
        Reveal();
    }

    public override void OnEndDrag(PointerEventData data)
    {
        if (tracking && data.pointerId != pointerId) return;
        base.OnEndDrag(data);
        tracking = revealedDuringDrag = false;
        extraDrag = 0f;
    }

    public override void OnScroll(PointerEventData data)
    {
        if (palaceDrawer != null && (palaceDrawer.IsOpen || palaceDrawer.OpenFraction > 0.001f))
            return;
        float gap = content != null ? BottomGap() : float.PositiveInfinity;
        base.OnScroll(data);
        if (!IsActive() || !CanReveal || content == null) return;
        if (data.scrollDelta.y >= 0f || Mathf.Abs(data.scrollDelta.x) > Mathf.Abs(data.scrollDelta.y))
        {
            extraWheel = 0f;
            return;
        }
        if (Time.unscaledTime - lastWheelTime > wheelResetDelay) extraWheel = 0f;
        lastWheelTime = Time.unscaledTime;
        if (BottomGap() > 0.5f)
        {
            extraWheel = 0f;
            return;
        }
        extraWheel += Mathf.Max(0f, -data.scrollDelta.y - gap / Mathf.Max(0.01f, scrollSensitivity));
        if (extraWheel < extraWheelDelta) return;
        Reveal();
        data.Use();
    }

    private float BottomGap()
    {
        content.GetWorldCorners(corners);
        float minY = float.PositiveInfinity;
        foreach (Vector3 corner in corners)
            minY = Mathf.Min(minY, View.InverseTransformPoint(corner).y);
        return Mathf.Max(0f, View.rect.yMin - minY);
    }

    private void Reveal()
    {
        extraDrag = extraWheel = 0f;
        StopMovement();
        verticalNormalizedPosition = 0f;
        palaceDrawer.Open();
    }
}
