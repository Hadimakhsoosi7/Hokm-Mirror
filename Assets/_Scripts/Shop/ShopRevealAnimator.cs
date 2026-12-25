using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fades and pops shop items in as they scroll into view, only for the first shop visit after launch.
/// Runs in a single Update without allocations and removes itself when every item is visible.
/// </summary>
[RequireComponent(typeof(ScrollRect))]
public sealed class ShopRevealAnimator : MonoBehaviour
{
    private const int ShopTab = 0;
    private const float Duration = 0.28f;
    private const float Stagger = 0.05f;
    private const float MaxQueueDelay = 0.2f;
    // Lets the first layout pass and the tab slide settle before anything appears.
    private const float StartDelay = 0.1f;
    // Above 0.8 so TextMeshPro does not rebuild its meshes for the scale change.
    private const float StartScale = 0.86f;
    private const float VisiblePart = 0.12f;
    // A slow frame delays the animation instead of skipping it.
    private const float MaxStep = 1f / 30f;

    private struct Item
    {
        public RectTransform rect;
        public CanvasGroup group;
        public Vector3 scale;
        public bool pops;
        public float startTime;
    }

    private static bool shownThisLaunch;

    private readonly List<Item> items = new List<Item>(32);
    private RectTransform viewport;
    private int firstRunning, nextHidden;
    private float clock, lastStartTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewLaunch() => shownThisLaunch = false;

    private void Awake()
    {
        enabled = false;
        if (shownThisLaunch || FooterMenu.Instance == null)
        {
            Destroy(this);
            return;
        }

        var scroll = GetComponent<ScrollRect>();
        viewport = scroll.viewport;
        CollectItems(scroll.content);
        FooterMenu.TabChanged += OnTabChanged;
        OnTabChanged();
    }

    private void OnDestroy() => FooterMenu.TabChanged -= OnTabChanged;

    private void OnTabChanged()
    {
        if (FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab != ShopTab) return;
        FooterMenu.TabChanged -= OnTabChanged;
        shownThisLaunch = true;
        enabled = true;
    }

    // Inactive items are collected too, because the chest section is switched on later.
    // Sections are in scroll order. A section is a title, or a panel holding buyable cards.
    private void CollectItems(RectTransform content)
    {
        var cards = new List<RectTransform>(8);
        foreach (RectTransform section in content)
        {
            cards.Clear();
            foreach (RectTransform child in section)
                if (child.GetComponent<Button>() != null) cards.Add(child);

            if (cards.Count == 0)
            {
                if (section.childCount > 0) Hide(section, false);
                continue;
            }

            cards.Sort(CompareReadingOrder);
            foreach (var card in cards) Hide(card, true);
        }
    }

    // Anchors are used because the first layout pass has not run yet.
    private static int CompareReadingOrder(RectTransform a, RectTransform b)
    {
        float rows = b.anchorMin.y - a.anchorMin.y;
        if (Mathf.Abs(rows) > 0.1f) return rows > 0f ? 1 : -1;
        return a.anchorMin.x.CompareTo(b.anchorMin.x);
    }

    private void Hide(RectTransform rect, bool pops)
    {
        if (!rect.TryGetComponent(out CanvasGroup group)) group = rect.gameObject.AddComponent<CanvasGroup>();
        var item = new Item { rect = rect, group = group, scale = rect.localScale, pops = pops };
        items.Add(item);
        Apply(item, 0f);
    }

    private void Update()
    {
        clock += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        if (clock < StartDelay) return;

        StartVisibleItems();

        for (int i = firstRunning; i < nextHidden; i++)
        {
            var item = items[i];
            float progress = item.rect ? Mathf.Clamp01((clock - item.startTime) / Duration) : 1f;
            if (item.rect) Apply(item, progress);
            if (progress >= 1f && i == firstRunning) firstRunning++;
        }

        if (firstRunning >= items.Count) Destroy(this);
    }

    private void StartVisibleItems()
    {
        Rect view = viewport.rect;
        while (nextHidden < items.Count)
        {
            var item = items[nextHidden];
            if (item.rect && item.rect.gameObject.activeInHierarchy)
            {
                Rect rect = item.rect.rect;
                float top = viewport.InverseTransformPoint(item.rect.TransformPoint(0f, rect.yMax, 0f)).y;
                if (top - rect.height * VisiblePart < view.yMin) return;

                // Items a shortcut or a fast fling jumped past are shown at once.
                bool passed = top - rect.height > view.yMax;
                item.startTime = passed
                    ? clock - Duration
                    : Mathf.Clamp(lastStartTime + Stagger, clock, clock + MaxQueueDelay);
                if (!passed) lastStartTime = item.startTime;
            }
            else item.startTime = clock - Duration;

            items[nextHidden++] = item;
        }
    }

    private static void Apply(in Item item, float progress)
    {
        float rest = 1f - progress;
        float eased = 1f - rest * rest * rest;
        item.group.alpha = eased;
        if (item.pops) item.rect.localScale = item.scale * Mathf.LerpUnclamped(StartScale, 1f, eased);
    }
}
