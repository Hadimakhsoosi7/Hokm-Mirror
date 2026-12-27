using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using UnityEngine;
using UnityEngine.UI;
using Tetra;

// Only the top 100 ranks are scrollable. The visible rows and a small
// buffer need GameObjects. The personal row stays outside the clipping mask.
[DefaultExecutionOrder(100)]
public sealed class LeaderboardPinnedRow : MonoBehaviour
{
    private const int RankLimit = 100;
    private const int EdgeInset = 12;
    private ScrollRect scroll;
    private RectMask2D mask;
    private Vector4 originalPadding;
    private RectTransform pinned;
    private int pinnedRank, visibleRanks, skip;
    private GameObject prefab;
    private float ratio, spacing, topPadding;
    private Func<int, object> lookup;
    private Action<LeaderboardRowUI, object> bind;
    private readonly List<LeaderboardRowUI> pool = new();
    private readonly List<object> bound = new();

    public static void ShowPlayers(ScrollRect scroll, GameObject prefab, IReadOnlyList<LeaderboardRow> rows,
        LeaderboardRow mine, int podium = 0, Func<long, string> format = null)
    {
        Show(scroll, prefab, rows, mine, mine?.Rank ?? 0, podium,
            (view, row, count) => view.Setup(row, format?.Invoke(row.Score), count));
    }

    public static void ShowClans(ScrollRect scroll, GameObject prefab, IReadOnlyList<ClanLeaderboardRow> rows,
        ClanLeaderboardRow mine)
    {
        if (mine != null)
            foreach (var row in rows)
                if (row.ClanId == mine.ClanId) { mine = row; break; }
        Show(scroll, prefab, rows, mine, mine?.Rank ?? 0, 0,
            (view, row, count) => view.SetupClan(row, mine != null && row.ClanId == mine.ClanId, count));
    }

    private static void Show<T>(ScrollRect scroll, GameObject prefab, IReadOnlyList<T> rows, T mine,
        int rank, int podium, Action<LeaderboardRowUI, T, int> setup) where T : class
    {
        if (scroll == null || scroll.content == null || prefab == null) return;
        if (!scroll.TryGetComponent<LeaderboardPinnedRow>(out var list))
            list = scroll.gameObject.AddComponent<LeaderboardPinnedRow>();
        var content = scroll.content;
        var layout = content.GetComponent<VerticalLayoutGroup>();
        list.scroll = scroll;
        list.prefab = prefab;
        list.spacing = layout.spacing;
        list.topPadding = layout.padding.top;
        list.ratio = prefab.GetComponent<AspectRatioFitter>().aspectRatio;
        layout.enabled = false;
        content.GetComponent<ContentSizeFitter>().enabled = false;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        list.mask = scroll.viewport.GetComponent<RectMask2D>();
        if (list.mask != null) list.originalPadding = list.mask.padding;
        var first = rows as LeaderboardPage<T>;
        // The unranked fallback still needs the size of the entire board.
        int total = Math.Max(first?.Total ?? 0, rows.Count);
        list.visibleRanks = Math.Min(total, RankLimit);
        list.skip = Math.Min(podium, list.visibleRanks);
        list.pinnedRank = rank > list.skip && rank <= list.visibleRanks ? rank : 0;
        var cache = new PageCache<T>(rows);
        list.lookup = cache.Find;
        list.bind = (view, value) => setup(view, (T)value, total);
        if (mine != null)
        {
            var view = Instantiate(prefab, scroll.transform).GetComponent<LeaderboardRowUI>();
            setup(view, mine, total);
            list.pinned = (RectTransform)view.transform;
            list.pinned.anchorMin = list.pinned.anchorMax = Vector2.one * 0.5f;
        }
        list.enabled = true;
        list.Refresh();
    }

    public static void Clear(ScrollRect scroll, Transform content)
    {
        if (scroll != null)
        {
            scroll.movementType = ScrollRect.MovementType.Clamped;
            if (scroll.TryGetComponent<LeaderboardPinnedRow>(out var list))
            {
                list.enabled = false;
                if (list.pinned != null) Remove(list.pinned);
                list.pinned = null;
                list.pool.Clear();
                list.bound.Clear();
                list.lookup = null;
                list.bind = null;
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 0f);
            }
        }
        foreach (Transform child in content) Remove(child);
    }

    private static void Remove(Transform child)
    {
        child.gameObject.SetActive(false);
        Destroy(child.gameObject);
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (lookup == null) return;
        var content = scroll.content;
        var root = (RectTransform)scroll.transform;
        float width = content.rect.width;
        if (width <= 0f || root.rect.height <= 0f) return;
        float height = width / ratio;
        float stride = height + spacing;
        bool footer = pinned != null && pinnedRank == 0;
        int count = visibleRanks - skip;
        float length = topPadding + count * stride + EdgeInset + (footer ? height : 0f);
        if (!Mathf.Approximately(content.rect.height, length))
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, length);

        float offset = content.anchoredPosition.y;
        int start = Mathf.Max(0, Mathf.FloorToInt((offset - topPadding) / stride) - 2);
        int capacity = Mathf.CeilToInt(root.rect.height / stride) + 6;
        int end = Mathf.Min(count, start + capacity);
        while (pool.Count < Mathf.Min(count, capacity))
        {
            var view = Instantiate(prefab, content).GetComponent<LeaderboardRowUI>();
            var rt = (RectTransform)view.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = new Vector2(0f, rt.sizeDelta.y);
            pool.Add(view);
            bound.Add(null);
        }
        for (int i = 0; i < pool.Count; i++)
        {
            int index = start + i;
            int rank = skip + index + 1;
            int slot = index % pool.Count;
            var view = pool[slot];
            var value = index < end && rank != pinnedRank ? lookup(rank) : null;
            if (value != null)
            {
                if (!ReferenceEquals(bound[slot], value)) bind(view, value);
                var rt = (RectTransform)view.transform;
                var position = new Vector2(0f, -topPadding - index * stride - height * 0.5f);
                if (rt.anchoredPosition != position) rt.anchoredPosition = position;
            }
            bound[slot] = value;
            if (view.gameObject.activeSelf != (value != null)) view.gameObject.SetActive(value != null);
        }
        if (pinned == null) return;
        float inset = Mathf.Min(EdgeInset + height * 0.5f, root.rect.height * 0.5f);
        float bottom = root.rect.yMin + inset;
        float top = root.rect.yMax - inset;
        float natural = root.rect.yMax + offset - topPadding - (pinnedRank - skip - 1) * stride - height * 0.5f;
        float y = footer ? bottom : Mathf.Clamp(natural, bottom, top);
        if (pinned.rect.width != width) pinned.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        var target = new Vector3(scroll.viewport.localPosition.x + scroll.viewport.rect.center.x, y, 0f);
        if (pinned.localPosition != target) pinned.localPosition = target;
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

    // Each render owns its cache. A late reply cannot populate another board.
    private sealed class PageCache<T> where T : class
    {
        private const int Size = LeaderboardPage<T>.Size;
        private readonly IReadOnlyList<T> first;
        private readonly LeaderboardPage<T> source;
        private readonly ConcurrentQueue<LeaderboardPage<T>> incoming = new();
        private readonly Dictionary<int, LeaderboardPage<T>> pages = new();
        private readonly Dictionary<int, float> pending = new();
        private readonly Queue<int> order = new();

        public PageCache(IReadOnlyList<T> rows)
        {
            first = rows;
            source = rows as LeaderboardPage<T>;
        }

        public object Find(int rank)
        {
            while (incoming.TryDequeue(out var page))
            {
                if (page.BoardId != source.BoardId || page.Count == 0) continue;
                pending.Remove(page.Number);
                if (!pages.ContainsKey(page.Number)) order.Enqueue(page.Number);
                pages[page.Number] = page;
                if (order.Count > 5) pages.Remove(order.Dequeue());
            }
            int number = (rank - 1) / Size + 1;
            int index = (rank - 1) % Size;
            if (source?.Load != null)
            {
                Request(number);
                // Start the next page before the visible rows reach the boundary.
                if (index >= Size - 12 && number * Size < Math.Min(source.Total, RankLimit)) Request(number + 1);
            }
            if (rank <= first.Count) return first[rank - 1];
            return pages.TryGetValue(number, out var data) && index < data.Count ? data[index] : null;
        }

        private void Request(int number)
        {
            if (number == 1 || (number - 1) * Size >= RankLimit || pages.ContainsKey(number)) return;
            // Bound concurrent requests when dragging the scrollbar across many pages.
            int expired = 0;
            foreach (var request in pending)
                if (request.Value <= Time.unscaledTime) { expired = request.Key; break; }
            if (expired != 0) pending.Remove(expired);
            if (pending.Count >= 2 || pending.ContainsKey(number)) return;
            pending[number] = Time.unscaledTime + 8f;
            source.Load(number, incoming.Enqueue);
        }
    }
}
