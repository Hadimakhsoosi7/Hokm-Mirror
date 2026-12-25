using System;
using UnityEngine;

public static partial class ThrowableChecks
{
    private static Rect GiftBounds(RectTransform rect, RectTransform canvas)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var corner in corners)
        {
            var p = canvas.InverseTransformPoint(corner);
            minX = Math.Min(minX, p.x); maxX = Math.Max(maxX, p.x);
            minY = Math.Min(minY, p.y); maxY = Math.Max(maxY, p.y);
        }
        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }

    private static bool GiftInside(Rect panel, Rect bounds) => panel.xMin >= bounds.xMin - .02f &&
        panel.xMax <= bounds.xMax + .02f && panel.yMin >= bounds.yMin - .02f && panel.yMax <= bounds.yMax + .02f;

    private static void GiftPositionTick(ThrowablePanelView view) => typeof(ThrowablePanelView).GetMethod("LateUpdate",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(view, null);

    private static void CheckGiftPanelPositioning()
    {
        int screenWidth = Screen.width, screenHeight = Screen.height;
        Rect safe = Screen.safeArea;
        try
        {
            Screen.width = 2532; Screen.height = 1170;
            Screen.safeArea = new Rect(0, 0, 2532, 1170);
            var canvasObject = new GameObject();
            canvasObject.SetActive(true);
            var canvas = canvasObject.AddComponent<Canvas>();
            var canvasRect = canvasObject.transform;
            canvasRect.rect = new Rect(-1266, -585, 2532, 1170);
            canvasRect.position = new Vector3(600, 330, 0);
            canvasRect.localScale = new Vector3(.7f, .7f, 1);
            var host = new GameObject();
            host.SetActive(true);
            host.transform.SetParent(canvasRect, false);
            var view = host.AddComponent<ThrowablePanelView>();
            var frame = new GameObject().transform;
            frame.SetParent(host.transform, false);
            // Same noncentral pivot and oversized aspect as the edited gameplay panel.
            frame.rect = new Rect(-757, -923.25f, 1514, 1231);
            var target = new GameObject().transform;
            target.SetParent(canvasRect, false);
            target.rect = new Rect(-12, -12, 24, 24);
            var inside = new Rect(-1242, -561, 2484, 1122);

            foreach (int seat in new[] { 1, 3 })
            {
                target.localPosition = new Vector3(seat == 1 ? 1220 : -1220, 140, 0);
                host.transform.localScale = new Vector3(.8f, .8f, 1);
                Check(view.PositionPanel(frame, target, seat, Vector2.zero) && GiftInside(GiftBounds(frame, canvasRect), inside),
                    "Large side gift panel fits with its authored 0.75 pivot during the opening animation, seat " + seat);
                foreach (float popScale in new[] { 1.08f, 1f })
                {
                    host.transform.localScale = new Vector3(popScale, popScale, 1);
                    GiftPositionTick(view);
                    Rect bounds = GiftBounds(frame, canvasRect), button = GiftBounds(target, canvasRect);
                    Check(GiftInside(bounds, inside) && (seat == 1 ? bounds.xMax <= button.xMin - 17.98f : bounds.xMin >= button.xMax + 17.98f),
                        "Side panel stays inside and toward the table through popup overshoot and final size, seat " + seat);
                }
                Check(frame.localScale.x < 1 && frame.rect.height == 1231 && frame.rect.yMin == -923.25f,
                    "An oversized display is fitted without rewriting the chosen size or pivot");
                view.ClearPositioning();
                Check(frame.localScale.x == 1 && frame.localScale.y == 1,
                    "Closing restores the authored frame scale after fitting a large panel");
            }

            frame.rect = new Rect(-250, -300, 500, 400);
            host.transform.localScale = Vector3.one;
            target.localPosition = new Vector3(0, 520, 0);
            view.PositionPanel(frame, target, 2, Vector2.zero);
            Check(GiftBounds(frame, canvasRect).yMax <= GiftBounds(target, canvasRect).yMin - 17.98f &&
                GiftInside(GiftBounds(frame, canvasRect), inside), "Top player's panel opens below the target marker");
            target.localPosition = new Vector3(0, -520, 0);
            view.PositionPanel(frame, target, 0, Vector2.zero);
            Check(GiftBounds(frame, canvasRect).yMin >= GiftBounds(target, canvasRect).yMax + 17.98f &&
                GiftInside(GiftBounds(frame, canvasRect), inside), "Bottom player's panel opens above the target marker");

            Screen.safeArea = new Rect(160, 20, 2292, 1080);
            var safeBounds = new Rect(-1082, -541, 2244, 1032);
            target.localPosition = new Vector3(-1250, 550, 0);
            view.PositionPanel(frame, target, 3, Vector2.zero);
            Check(GiftInside(GiftBounds(frame, canvasRect), safeBounds), "Panel avoids cutout and screen-edge insets in the canvas coordinate system");
            view.respectSafeArea = false;
            GiftPositionTick(view);
            Check(GiftInside(GiftBounds(frame, canvasRect), inside) && GiftBounds(frame, canvasRect).xMin < safeBounds.xMin,
                "Safe-area fitting can be disabled independently from keeping the panel on its canvas");
            view.respectSafeArea = true;
            view.PositionPanel(frame, null, 1, Vector2.zero);
            Rect centered = GiftBounds(frame, canvasRect);
            Check(Math.Abs(centered.center.x - safeBounds.center.x) < .02 && Math.Abs(centered.center.y - safeBounds.center.y) < .02,
                "A missing target marker opens the frame in the middle of the usable canvas");

            target.localPosition = new Vector3(-900, 0, 0);
            view.PositionPanel(frame, target, 3, Vector2.zero);
            Rect originalPosition = GiftBounds(frame, canvasRect);
            view.PositionPanel(frame, target, 3, new Vector2(30, -80));
            Rect offsetPosition = GiftBounds(frame, canvasRect);
            Check(Math.Abs(offsetPosition.center.x - originalPosition.center.x - 30) < .02 &&
                Math.Abs(offsetPosition.center.y - originalPosition.center.y + 80) < .02,
                "Inspector offsets remain available as fine adjustments in canvas units");
            view.PositionPanel(frame, target, 3, new Vector2(99999, -99999));
            Check(GiftInside(GiftBounds(frame, canvasRect), safeBounds), "Additional Inspector offsets cannot push the panel off-screen");
            view.PositionPanel(frame, target, 3, Vector2.zero);
            frame.rect = new Rect(-850, -1050, 1700, 1400);
            GiftPositionTick(view);
            Check(GiftInside(GiftBounds(frame, canvasRect), safeBounds) && frame.localScale.x < 1,
                "Editing frame size while open immediately updates its placement and fit");
            frame.rect = new Rect(-250, -300, 500, 400);
            GiftPositionTick(view);
            Check(frame.localScale.x == 1 && frame.localScale.y == 1,
                "Returning to a fitting size restores full scale instead of accumulating shrinkage");
            Vector3 stable = frame.position;
            for (int i = 0; i < 80; i++) GiftPositionTick(view);
            Check(Math.Abs(frame.position.x - stable.x) < .02 && Math.Abs(frame.position.y - stable.y) < .02,
                "Repeated placement does not accumulate positional drift");

            view.ClearPositioning();
            frame.localScale = new Vector3(.9f, .9f, 1);
            frame.localRotation = Quaternion.Euler(0, 0, 13);
            view.PositionPanel(frame, target, 3, Vector2.zero);
            Check(GiftInside(GiftBounds(frame, canvasRect), safeBounds) && frame.localRotation.zAngle == 13,
                "Bounds include all four corners of a rotated frame without changing its authored rotation");
            view.ClearPositioning();
            Check(frame.localScale.x == .9f && frame.localScale.y == .9f,
                "Cleanup restores a nondefault authored scale exactly");

            Screen.safeArea = new Rect();
            view.PositionPanel(frame, target, 3, Vector2.zero);
            Check(GiftInside(GiftBounds(frame, canvasRect), inside), "An unavailable screen safe area falls back to canvas bounds");
            view.ClearPositioning();
            Check(!view.PositionPanel(host.transform, target, 1, Vector2.zero) && host.transform.localScale.x == 1,
                "The fullscreen root containing the modal is never repositioned or shrunk as the frame");
        }
        finally
        {
            Screen.width = screenWidth; Screen.height = screenHeight; Screen.safeArea = safe;
        }
    }
}
