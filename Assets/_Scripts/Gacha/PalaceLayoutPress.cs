using UnityEngine;
using UnityEngine.EventSystems;

// Keep the original upgrade Button as the press target until the board takes over.
public sealed class PalaceLayoutPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, ICancelHandler
{
    internal PalaceLayoutEditor editor;
    internal string uid;
    // Compare instances, not ids: the menu input module rewrites pointerId when another finger lands.
    private PointerEventData pointer;
    private bool forwarded, swiping;

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnBeginDrag(PointerEventData e) { }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        if (pointer != null)
        {
            if (pointer != e && Input.touchCount > 1) return;
            // The release of the previous press was lost.
            CancelGesture();
        }
        pointer = e;
        forwarded = editor.Press(uid, e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (pointer != e) return;
        if (forwarded) editor.Drag(e);
        if (editor.Editing)
        {
            e.eligibleForClick = false;
            return;
        }
        if (!swiping && (e.position - e.pressPosition).sqrMagnitude > editor.Threshold * editor.Threshold)
        {
            if (forwarded) editor.AbortPress(e);
            forwarded = false;
            swiping = true;
            e.eligibleForClick = false;
            FooterMenu.Instance.OnBeginDrag(e);
        }
        if (swiping) FooterMenu.Instance.OnDrag(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (pointer != e) return;
        if (editor.Editing || swiping) e.eligibleForClick = false;
        bool release = forwarded;
        forwarded = false;
        if (!swiping) pointer = null;
        if (release) editor.Release(e);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (pointer != e) return;
        if (!swiping) { CancelGesture(); return; }
        swiping = false;
        pointer = null;
        if (!FooterMenu.Instance) return;
        FooterMenu.Instance.OnEndDrag(e);
        // Still dragging means the footer ignored a swapped finger. Do not leave the tab swipe locked.
        FooterMenu.Instance.CancelDrag();
    }

    public void OnCancel(BaseEventData e) => CancelGesture();
    private void OnDisable() => CancelGesture();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelGesture(); }
    private void OnApplicationPause(bool paused) { if (paused) CancelGesture(); }

    private void CancelGesture()
    {
        bool abort = forwarded, cancelSwipe = swiping;
        var cancelledPointer = pointer;
        forwarded = swiping = false;
        pointer = null;
        try
        {
            if (abort) editor?.AbortPress(cancelledPointer);
        }
        finally
        {
            if (cancelSwipe && FooterMenu.Instance) FooterMenu.Instance.CancelDrag();
        }
    }
}
