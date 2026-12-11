using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MenuChatScrollRect : ScrollRect
{
    private int? activePointerId;
    private FooterMenu swipeTarget;

    public override void OnBeginDrag(PointerEventData eventData)
    {
        if (activePointerId.HasValue || eventData.button != PointerEventData.InputButton.Left || !IsActive())
            return;

        activePointerId = eventData.pointerId;
        Vector2 movement = eventData.position - eventData.pressPosition;
        var footer = FooterMenu.Instance;
        if (!horizontal && Mathf.Abs(movement.x) > Mathf.Abs(movement.y) &&
            footer != null && footer.isActiveAndEnabled)
        {
            swipeTarget = footer;
            footer.OnBeginDrag(eventData);
            return;
        }

        base.OnBeginDrag(eventData);
    }

    public override void OnDrag(PointerEventData eventData)
    {
        if (activePointerId != eventData.pointerId) return;

        if (swipeTarget != null) swipeTarget.OnDrag(eventData);
        else base.OnDrag(eventData);
    }

    public override void OnEndDrag(PointerEventData eventData)
    {
        if (activePointerId != eventData.pointerId) return;

        var footer = swipeTarget;
        activePointerId = null;
        swipeTarget = null;
        if (footer != null) footer.OnEndDrag(eventData);
        else base.OnEndDrag(eventData);
    }

    protected override void OnDisable()
    {
        activePointerId = null;
        swipeTarget = null;
        base.OnDisable();
    }
}
