using UnityEngine;
using UnityEngine.EventSystems;

// Keep the original upgrade Button as the press target until the board takes over.
public sealed class PalaceLayoutPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal PalaceLayoutEditor editor;
    internal string uid;
    private int? pointer;
    private bool forwarded, swiping;

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnBeginDrag(PointerEventData e) { }

    public void OnPointerDown(PointerEventData e)
    {
        if (pointer.HasValue || e.button != PointerEventData.InputButton.Left) return;
        pointer = e.pointerId;
        forwarded = editor.Press(uid, e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (pointer != e.pointerId) return;
        if (forwarded) editor.Drag(e);
        if (editor.Editing)
        {
            e.eligibleForClick = false;
            return;
        }
        if (!swiping && (e.position - e.pressPosition).sqrMagnitude > editor.Threshold * editor.Threshold)
        {
            if (forwarded) editor.AbortPress();
            forwarded = false;
            swiping = true;
            e.eligibleForClick = false;
            FooterMenu.Instance.OnBeginDrag(e);
        }
        if (swiping) FooterMenu.Instance.OnDrag(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (pointer != e.pointerId) return;
        if (editor.Editing || swiping) e.eligibleForClick = false;
        if (forwarded) editor.Release(e);
        forwarded = false;
        if (!swiping) pointer = null;
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (pointer != e.pointerId || !swiping) return;
        swiping = false;
        pointer = null;
        FooterMenu.Instance.OnEndDrag(e);
    }

    private void OnDisable()
    {
        if (forwarded) editor.AbortPress();
        forwarded = swiping = false;
        pointer = null;
    }
}
