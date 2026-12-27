using UnityEngine;
using UnityEngine.UI;
using Tetra;

// Keep a single interactive row. The layout group positions its slot while the
// row itself can slide to either edge without being clipped by the viewport.
[DefaultExecutionOrder(100)]
public sealed class LeaderboardPinnedRow : MonoBehaviour
{
    private const int EdgeInset = 12;
    private RectTransform row;
    private RectTransform slot;
    private RectMask2D mask;
    private Vector4 originalPadding;
    private bool listed;

    public static void ShowPlayer(ScrollRect scroll, GameObject prefab, LeaderboardRow mine,
        LeaderboardRowUI view, int listedCount, System.Func<long, string> formatScore = null)
    {
        if (mine == null || scroll == null || scroll.content == null) return;
        bool inList = view != null;
        if (!inList)
        {
            view = Instantiate(prefab, scroll.content).GetComponent<LeaderboardRowUI>();
            view.Setup(mine, formatScore?.Invoke(mine.Score), listedCount);
        }
        Pin(scroll, view, inList);
    }

    public static void Pin(ScrollRect scroll, LeaderboardRowUI view, bool inList)
    {
        if (scroll == null || scroll.viewport == null || view == null) return;
        var fitter = view.GetComponent<AspectRatioFitter>();
        if (fitter == null) return;

        var pin = view.gameObject.AddComponent<LeaderboardPinnedRow>();
        pin.row = (RectTransform)view.transform;
        pin.listed = inList;
        pin.mask = scroll.viewport.GetComponent<RectMask2D>();
        if (pin.mask != null) pin.originalPadding = pin.mask.padding;

        // Reserve the same height as the prefab, including on a canvas resize.
        var space = new GameObject("MyRankSlot", typeof(RectTransform), typeof(AspectRatioFitter));
        pin.slot = (RectTransform)space.transform;
        pin.slot.SetParent(scroll.content, false);
        pin.slot.SetSiblingIndex(pin.row.GetSiblingIndex());
        var sizing = space.GetComponent<AspectRatioFitter>();
        sizing.aspectRatio = fitter.aspectRatio;
        sizing.aspectMode = fitter.aspectMode;
        pin.row.SetParent(scroll.transform, false);
        pin.row.anchorMin = pin.row.anchorMax = new Vector2(0.5f, 0.5f);
        // The extra slot already reserves the pinned footer and one normal row gap.
        if (!inList && scroll.content.TryGetComponent<VerticalLayoutGroup>(out var layout))
            layout.padding.bottom = EdgeInset;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        pin.UpdatePosition();
    }

    public static void Clear(ScrollRect scroll, Transform content)
    {
        if (scroll != null)
        {
            scroll.movementType = ScrollRect.MovementType.Clamped;
            if (content.TryGetComponent<VerticalLayoutGroup>(out var layout))
                layout.padding.bottom = EdgeInset + Mathf.RoundToInt(layout.spacing);
            foreach (Transform child in scroll.transform)
                if (child.TryGetComponent<LeaderboardPinnedRow>(out _)) Remove(child);
        }
        foreach (Transform child in content) Remove(child);
    }

    private static void Remove(Transform child)
    {
        child.gameObject.SetActive(false);
        Destroy(child.gameObject);
    }

    private void LateUpdate() => UpdatePosition();

    private void UpdatePosition()
    {
        if (slot == null) return;
        var root = (RectTransform)row.parent;
        var bounds = root.rect;
        var position = root.InverseTransformPoint(slot.position);
        float height = slot.rect.height;
        float inset = Mathf.Min(EdgeInset + height * 0.5f, bounds.height * 0.5f);
        float bottom = bounds.yMin + inset;
        float top = bounds.yMax - inset;
        float y = listed ? Mathf.Clamp(position.y, bottom, top) : bottom;
        if (row.rect.width != slot.rect.width)
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, slot.rect.width);
        var target = new Vector3(position.x, y, 0f);
        if (row.localPosition != target) row.localPosition = target;

        // Keep the text of passing rows out of the pinned row's rounded edges.
        if (mask == null) return;
        var padding = originalPadding;
        if (y == bottom) padding.y = height + EdgeInset;
        else if (y == top) padding.w = height + EdgeInset;
        if (mask.padding != padding) mask.padding = padding;
    }

    private void OnDisable()
    {
        if (mask != null) mask.padding = originalPadding;
    }
}
