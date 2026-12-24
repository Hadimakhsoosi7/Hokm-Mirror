using UnityEngine;
using UnityEngine.EventSystems;

namespace AvrinGames.Palace
{
    /// <summary>
    /// Press logic on a transparent surface over the stage:
    /// tap = ItemTapped event (or select while arranging); hold = lift, enter arranging and drag.
    /// A selected item can be dragged right away, without waiting for the hold.
    /// </summary>
    public class PalaceInteraction : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IDragHandler, IBeginDragHandler, IInitializePotentialDragHandler,
        IEndDragHandler, ICancelHandler
    {
        enum State { Idle, Pressing, Dragging, Ignoring }

        [SerializeField] PalaceController controller;
        [SerializeField] PalaceBoardView board;
        [SerializeField] PalaceFeedback feedback;
        [SerializeField] PalaceToast toast;
        [SerializeField, TextArea] string blockedMessage = "اینجا جا نیست";

        State state;
        int pointerId;
        Camera eventCamera;
        Vector2 pressScreen, currentScreen;
        float pressTime;
        string uid;
        PalaceItemView view;

        // Drag
        Vector2 grabOffset, velocity;
        Vector2 dragStartRoom;
        int startX, startY, cellX, cellY;
        bool cellOk;
        bool dragVisualsActive;

        PalaceConfig Config => controller.Config;
        float ThresholdPixels => Config.dragThreshold * Screen.width / 1080f;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnBeginDrag(PointerEventData e) { }

        public void OnPointerDown(PointerEventData e) => Press(e, null);

        internal bool Press(PointerEventData e, string menuUid)
        {
            if (state != State.Idle || controller.InputLocked) return false;
            pointerId = e.pointerId;
            eventCamera = e.pressEventCamera;
            pressScreen = currentScreen = e.position;
            pressTime = 0f;

            uid = menuUid ?? (board.ScreenToRoom(e.position, eventCamera, out var room) ? board.Pick(room) : null);
            view = board.GetView(uid);
            if (view == null)
            {
                state = State.Ignoring;
                if (controller.IsEditMode) controller.Select(null);
                return true;
            }
            state = State.Pressing;
            if (controller.IsDraft && controller.IsEditMode && controller.SelectedUid != uid)
                controller.Select(null);
            view.PressAnticipate();
            return true;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == pointerId) currentScreen = e.position;
        }

        void Update()
        {
            try
            {
                if (state == State.Pressing) UpdatePress();
                else if (state == State.Dragging) UpdateDrag();
            }
            catch
            {
                CancelPress();
                throw;
            }
        }

        void UpdatePress()
        {
            pressTime += Time.unscaledDeltaTime;
            bool movedFar = (currentScreen - pressScreen).sqrMagnitude > ThresholdPixels * ThresholdPixels;
            bool canDragImmediately = controller.IsEditMode && (controller.IsDraft || controller.SelectedUid == uid);

            if (movedFar && !canDragImmediately)
            {
                // The finger slid away before the hold finished; this isn't a hold.
                view.PressRelease();
                state = State.Ignoring;
            }
            else if (movedFar || pressTime >= Config.holdSeconds)
            {
                BeginDrag();
            }
        }

        void BeginDrag()
        {
            var item = controller.Layout.Find(uid);
            startX = cellX = item.x;
            startY = cellY = item.y;
            cellOk = true;
            velocity = Vector2.zero;

            state = State.Dragging;
            controller.InputLocked = true;
            controller.EnterEditFromHold();
            controller.Select(uid);

            board.ScreenToRoom(controller.IsDraft ? pressScreen : currentScreen, eventCamera, out dragStartRoom);
            grabOffset = view.AnchoredPosition - new Vector2(dragStartRoom.x, -dragStartRoom.y);

            view.StopMoving();
            view.Lift();
            dragVisualsActive = true;
            board.BeginDragVisuals(uid);
            board.UpdateGhost(uid, cellX, cellY, true);
            feedback.Lift();
        }

        void UpdateDrag()
        {
            board.ScreenToRoom(currentScreen, eventCamera, out var room);

            Vector2 target = new Vector2(room.x, -room.y) + grabOffset;
            view.AnchoredPosition = Vector2.SmoothDamp(view.AnchoredPosition, target, ref velocity,
                Config.dragSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            var def = Config.GetItem(controller.Layout.Find(uid).defId);
            var footprint = def.Footprint;
            Vector2 delta = room - dragStartRoom;
            int nx = Mathf.Clamp(Mathf.RoundToInt(startX + delta.x / Config.cellSize),
                Mathf.CeilToInt(Config.horizontalInset - footprint.offsetX),
                Mathf.FloorToInt(Config.columns - Config.horizontalInset - def.width - footprint.offsetX));
            int ny = Mathf.Clamp(Mathf.RoundToInt(startY + delta.y / Config.cellSize),
                Mathf.CeilToInt(-footprint.offsetY), Mathf.FloorToInt(Config.rows - def.height - footprint.offsetY));

            if (nx == cellX && ny == cellY) return;
            cellX = nx; cellY = ny;
            cellOk = controller.CanPlace(uid, def.id, nx, ny);
            board.UpdateGhost(uid, nx, ny, cellOk);
            feedback.Tick();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            try
            {
                switch (state)
                {
                    case State.Pressing:
                        view.PressRelease();
                        if (controller.IsEditMode)
                        {
                            bool wasSelected = controller.SelectedUid == uid;
                            controller.Select(wasSelected ? null : uid);
                            if (!wasSelected) view.Pulse();
                            feedback.UiTap();
                        }
                        else controller.RaiseItemTapped(uid);
                        break;
                    case State.Dragging:
                        currentScreen = e.position;
                        UpdateDrag();
                        EndDrag();
                        break;
                }
            }
            finally { ClearPress(); }
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            if (state == State.Dragging) OnPointerUp(e);
            else CancelPress();
        }

        public void OnCancel(BaseEventData e) => CancelPress();
        void OnApplicationFocus(bool focused) { if (!focused) CancelPress(); }
        void OnApplicationPause(bool paused) { if (paused) CancelPress(); }

        void EndDrag()
        {
            var cfg = Config;
            var item = controller.Layout.Find(uid);
            var def = cfg.GetItem(item.defId);
            bool changed = cellX != startX || cellY != startY;
            bool accepted = cellOk || !changed;

            var landed = view;
            board.EndDragVisuals();
            dragVisualsActive = false;

            if (accepted && changed)
            {
                controller.MoveItem(uid, cellX, cellY);
                var rect = cfg.SpriteRect(def, cellX, cellY, item.flip);
                var footprint = cfg.FootprintRect(def, cellX, cellY);
                if (!def.isFloorItem) landed.Root.SetAsLastSibling();
                landed.MoveTo(PalaceBoardView.RootPosition(rect), 0.16f, LeanTweenType.easeOutQuad, () =>
                {
                    landed.Land();
                    feedback.Drop(footprint);
                    board.ApplyDrawOrder();
                });
                return;
            }

            // Rejected or unmoved: fly home.
            var home = PalaceBoardView.RootPosition(cfg.SpriteRect(def, item.x, item.y, item.flip));
            if (accepted)
            {
                landed.MoveTo(home, 0.16f, LeanTweenType.easeOutQuad, board.ApplyDrawOrder);
                landed.Settle();
            }
            else
            {
                landed.MoveTo(home, cfg.moveTweenSeconds, LeanTweenType.easeOutCubic, board.ApplyDrawOrder);
                landed.Settle();
                landed.Shake();
                feedback.Error();
                if (toast != null) toast.Show(blockedMessage);
            }
        }

        void OnDisable()
        {
            if (!gameObject.scene.isLoaded) return;
            CancelPress();
        }

        internal void CancelPress(int? expectedPointer = null)
        {
            if (expectedPointer.HasValue && expectedPointer.Value != pointerId) return;
            try
            {
                if (state == State.Dragging)
                {
                    cellX = startX; cellY = startY; cellOk = true;
                    EndDrag();
                }
                else if (state == State.Pressing && view != null)
                {
                    view.PressRelease();
                }
            }
            finally { ClearPress(); }
        }

        void ClearPress()
        {
            bool releaseLock = state == State.Dragging;
            state = State.Idle;
            uid = null;
            view = null;
            try
            {
                if (dragVisualsActive && board) board.EndDragVisuals();
            }
            finally
            {
                dragVisualsActive = false;
                // An idle interaction must not clear the separate server-save lock.
                if (releaseLock && controller) controller.InputLocked = false;
            }
        }
    }
}
