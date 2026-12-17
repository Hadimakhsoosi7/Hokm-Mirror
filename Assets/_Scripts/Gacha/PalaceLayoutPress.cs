using UnityEngine;
using UnityEngine.EventSystems;

// Keep the original upgrade Button as the press target until the board takes over.
public sealed class PalaceLayoutPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, ICancelHandler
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
            if (forwarded) editor.AbortPress(e.pointerId);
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
        bool release = forwarded;
        forwarded = false;
        if (!swiping) pointer = null;
        if (release) editor.Release(e);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (pointer != e.pointerId) return;
        if (!swiping) { CancelGesture(); return; }
        swiping = false;
        pointer = null;
        if (FooterMenu.Instance) FooterMenu.Instance.OnEndDrag(e);
    }

    public void OnCancel(BaseEventData e) => CancelGesture();
    private void OnDisable() => CancelGesture();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelGesture(); }
    private void OnApplicationPause(bool paused) { if (paused) CancelGesture(); }

    private void CancelGesture()
    {
        bool abort = forwarded, cancelSwipe = swiping;
        int? cancelledPointer = pointer;
        forwarded = swiping = false;
        pointer = null;
        try
        {
            if (abort) editor?.AbortPress(cancelledPointer);
        }
        finally
        {
            if (cancelSwipe && FooterMenu.Instance) FooterMenu.Instance.CancelDrag(cancelledPointer);
        }
    }
}
