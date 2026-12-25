using System;
using UnityEngine;
using UnityEngine.UI;

public class ThrowablePanelView : MonoBehaviour
{
    [Header("Scroll Sections")]
    public ScrollRect scrollRect;
    public RectTransform content;
    public GridLayoutGroup unlockedGrid;
    public GridLayoutGroup lockedGrid;
    public RectTransform lockedHeader;
    [Min(1)] public int columns = 4;
    [Min(1)] public int visibleRows = 3;
    public float cellAspectRatio = 0.875f;

    [Header("Positioning")]
    [Min(0f)] public float screenPadding = 24f;
    [Min(0f)] public float targetGap = 18f;
    public bool respectSafeArea = true;

    [Header("Locked Item Popup")]
    public GameObject notificationPopup;

    private int unlockedCount, lockedCount;
    private float lastWidth = -1f, lastHeight = -1f;
    private RectTransform positionedPanel, positionTarget;
    private Vector3 authoredPanelScale;
    private Vector2 positionOffset;
    private int positionSeat;
    private readonly Vector3[] positionCorners = new Vector3[4];

    public Transform UnlockedParent => unlockedGrid != null ? unlockedGrid.transform : null;
    public Transform LockedParent => lockedGrid != null ? lockedGrid.transform : null;

    public void RefreshSections(int openCount, int closedCount, bool resetScroll)
    {
        unlockedCount = Math.Max(0, openCount);
        lockedCount = Math.Max(0, closedCount);
        if (unlockedGrid != null) unlockedGrid.gameObject.SetActive(unlockedCount > 0);
        if (lockedGrid != null) lockedGrid.gameObject.SetActive(lockedCount > 0);
        if (lockedHeader != null) lockedHeader.gameObject.SetActive(lockedCount > 0);
        RebuildLayout();
        if (resetScroll && scrollRect != null)
        {
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void LateUpdate()
    {
        if (positionedPanel != null)
            PlacePanel(positionedPanel, positionTarget, positionSeat, positionOffset, true, authoredPanelScale);
        if (scrollRect == null || scrollRect.viewport == null) return;
        var area = scrollRect.viewport.rect;
        if (Math.Abs(area.width - lastWidth) > 0.1f || Math.Abs(area.height - lastHeight) > 0.1f)
            RebuildLayout();
    }

    private void RebuildLayout()
    {
        if (scrollRect == null || scrollRect.viewport == null || content == null ||
            unlockedGrid == null || lockedGrid == null) return;
        float width = scrollRect.viewport.rect.width;
        float height = scrollRect.viewport.rect.height;
        if (width <= 0f || height <= 0f) return;
        lastWidth = width;
        lastHeight = height;
        int cols = Math.Max(1, columns), rows = Math.Max(1, visibleRows);
        float aspect = Math.Max(0.1f, cellAspectRatio);
        float horizontalGap = width * 0.025f;
        float cellWidth = (width - (cols - 1) * horizontalGap) / cols;
        float cellHeight = Math.Min(cellWidth / aspect, height / (rows + (rows - 1) * 0.05f));
        cellWidth = cellHeight * aspect;
        float rowGap = cellHeight * 0.05f;
        ConfigureGrid(unlockedGrid, cols, cellWidth, cellHeight, horizontalGap, rowGap);
        ConfigureGrid(lockedGrid, cols, cellWidth, cellHeight, horizontalGap, rowGap);

        float openHeight = GridHeight(unlockedCount, cols, cellHeight, rowGap);
        float closedHeight = GridHeight(lockedCount, cols, cellHeight, rowGap);
        float headerHeight = cellHeight * 0.4f;
        float offset = 0f;
        Place((RectTransform)unlockedGrid.transform, offset, openHeight);
        offset += openHeight;
        if (lockedCount > 0)
        {
            if (unlockedCount > 0) offset += rowGap;
            if (lockedHeader != null) Place(lockedHeader, offset, headerHeight);
            offset += headerHeight + rowGap;
            Place((RectTransform)lockedGrid.transform, offset, closedHeight);
            offset += closedHeight;
        }
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Math.Max(height, offset));
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)unlockedGrid.transform);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lockedGrid.transform);
    }

    private static void ConfigureGrid(GridLayoutGroup grid, int cols, float width, float height, float gapX, float gapY)
    {
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = cols;
        grid.cellSize = new Vector2(width, height);
        grid.spacing = new Vector2(gapX, gapY);
    }

    private static float GridHeight(int count, int cols, float cellHeight, float gap)
    {
        int rows = (count + cols - 1) / cols;
        return rows == 0 ? 0f : rows * cellHeight + (rows - 1) * gap;
    }

    private static void Place(RectTransform rect, float offset, float height)
    {
        rect.anchoredPosition = new Vector2(0f, -offset);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    public bool ShowNotificationPopup()
    {
        if (notificationPopup == null) return false;
        AutoPanelAnimator.OpenPopup(notificationPopup);
        return true;
    }

    public bool PositionPanel(RectTransform panel, RectTransform target, int seat, Vector2 extraOffset)
    {
        if (panel == null || panel == transform) return false;
        if (positionedPanel != panel)
        {
            ClearPositioning();
            authoredPanelScale = panel.localScale;
        }
        positionedPanel = panel;
        positionTarget = target;
        positionSeat = seat;
        positionOffset = extraOffset;
        Canvas.ForceUpdateCanvases();
        return PlacePanel(panel, target, seat, extraOffset, true, authoredPanelScale);
    }

    public void ClearPositioning()
    {
        if (positionedPanel != null) positionedPanel.localScale = authoredPanelScale;
        positionedPanel = null;
        positionTarget = null;
    }

    private void OnDisable()
    {
        ClearPositioning();
    }

    public void FitPanelToCanvas(RectTransform panel)
    {
        if (panel == null || panel == transform) return;
        Canvas.ForceUpdateCanvases();
        PlacePanel(panel, null, 0, Vector2.zero, false, panel.localScale);
    }

    private bool PlacePanel(RectTransform panel, RectTransform target, int seat, Vector2 extraOffset, bool besideTarget, Vector3 baseScale)
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return false;
        canvas = canvas.rootCanvas;
        var canvasRect = canvas.rootCanvas.transform as RectTransform;
        if (canvasRect == null) return false;
        Rect bounds = PlacementBounds(canvas, canvasRect);
        if (bounds.width <= 0f || bounds.height <= 0f) return false;

        // Measure the actual corners, including the authored pivot and the current popup animation.
        // Always start from the authored scale so a small display never permanently shrinks the prefab.
        panel.localScale = baseScale;
        Rect panelBounds = RelativeBounds(panel, canvasRect);
        if (panelBounds.width <= 0.001f || panelBounds.height <= 0.001f) return false;
        float fit = Math.Min(1f, Math.Min(bounds.width / panelBounds.width, bounds.height / panelBounds.height));
        if (fit < 1f)
        {
            panel.localScale = new Vector3(baseScale.x * fit, baseScale.y * fit, baseScale.z);
            panelBounds = RelativeBounds(panel, canvasRect);
        }

        Vector2 center = panelBounds.center;
        if (besideTarget)
        {
            if (target != null)
            {
                Rect button = RelativeBounds(target, canvasRect);
                center = button.center;
                float gap = Math.Max(0f, targetGap);
                switch (seat)
                {
                    case 1: center.x = button.xMin - gap - panelBounds.width * 0.5f; break;
                    case 2: center.y = button.yMin - gap - panelBounds.height * 0.5f; break;
                    case 3: center.x = button.xMax + gap + panelBounds.width * 0.5f; break;
                    default: center.y = button.yMax + gap + panelBounds.height * 0.5f; break;
                }
            }
            else center = bounds.center;
            center += extraOffset;
        }
        center.x = ClampCenter(center.x, bounds.xMin, bounds.xMax, panelBounds.width);
        center.y = ClampCenter(center.y, bounds.yMin, bounds.yMax, panelBounds.height);
        panel.position += canvasRect.TransformVector(new Vector3(center.x - panelBounds.center.x, center.y - panelBounds.center.y, 0f));
        return true;
    }

    private Rect RelativeBounds(RectTransform rect, RectTransform canvasRect)
    {
        rect.GetWorldCorners(positionCorners);
        Vector3 first = canvasRect.InverseTransformPoint(positionCorners[0]);
        float left = first.x, right = first.x, bottom = first.y, top = first.y;
        for (int i = 1; i < positionCorners.Length; i++)
        {
            Vector3 point = canvasRect.InverseTransformPoint(positionCorners[i]);
            left = Math.Min(left, point.x); right = Math.Max(right, point.x);
            bottom = Math.Min(bottom, point.y); top = Math.Max(top, point.y);
        }
        return new Rect(left, bottom, right - left, top - bottom);
    }

    private Rect PlacementBounds(Canvas canvas, RectTransform canvasRect)
    {
        Rect bounds = canvasRect.rect;
        Rect safe = Screen.safeArea;
        if (respectSafeArea && canvas.renderMode != RenderMode.WorldSpace && safe.width > 0f && safe.height > 0f)
        {
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, safe.min, camera, out var low) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, safe.max, camera, out var high))
            {
                float left = Math.Max(bounds.xMin, Math.Min(low.x, high.x));
                float right = Math.Min(bounds.xMax, Math.Max(low.x, high.x));
                float bottom = Math.Max(bounds.yMin, Math.Min(low.y, high.y));
                float top = Math.Min(bounds.yMax, Math.Max(low.y, high.y));
                if (right > left && top > bottom) bounds = new Rect(left, bottom, right - left, top - bottom);
            }
        }
        float padding = Math.Min(Math.Max(0f, screenPadding), Math.Min(bounds.width, bounds.height) * 0.25f);
        return new Rect(bounds.xMin + padding, bounds.yMin + padding, bounds.width - padding * 2f, bounds.height - padding * 2f);
    }

    private static float ClampCenter(float center, float min, float max, float size)
    {
        if (size >= max - min) return (min + max) * 0.5f;
        return Math.Min(Math.Max(center, min + size * 0.5f), max - size * 0.5f);
    }

    public void HideNotificationPopup()
    {
        if (notificationPopup != null) notificationPopup.SetActive(false);
    }
}
