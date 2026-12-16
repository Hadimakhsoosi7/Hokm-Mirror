using EnhancedUI.EnhancedScroller;
using System.Collections.Generic;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ChatScrollerController : MonoBehaviour, IEnhancedScrollerDelegate
{
    [SerializeField] private EnhancedScroller scroller;
    [SerializeField] private ChatMessageUI messagePrefab;
    [SerializeField] private ScrollRect standardScroll;
    [SerializeField] private RectTransform standardContent;
    // Keep a lightweight layout slot per message and recycle the expensive bubbles.
    private sealed class MessageSlot
    {
        public LayoutElement layout;
        public RectTransform rect;
        public ChatMessageUI bubble;
        public float measuredWidth;
    }
    private readonly List<MessageSlot> standardRows = new List<MessageSlot>();
    private readonly Stack<ChatMessageUI> spareBubbles = new Stack<ChatMessageUI>();
    private float lastScrollY = float.NaN;
    private float rowSpacing;
    private bool standardDirty, standardBottom;
    private float standardPosition;
    private Vector2 standardViewportSize;
    private bool standardWasAtBottom = true;
    private TMP_Text measuringText;
    public RectTransform ScrollBox => standardScroll != null ? (RectTransform)standardScroll.transform : (RectTransform)transform;

    [SerializeField] private float baseMessageHeight = 120f;
    [Header("Dynamic Height Settings")]
    [SerializeField] private float minCellHeight = 120f;

    private List<TetraServer.ChatRoom.Message> messages = new List<TetraServer.ChatRoom.Message>();
    private Dictionary<int, float> heightCache = new Dictionary<int, float>();
    private HashSet<int> animatedIndexes = new HashSet<int>();
    private bool followSentMessage;
    public bool IsAwayFromLatest => standardScroll != null ?
        standardScroll.verticalNormalizedPosition * Mathf.Max(0, standardContent.rect.height - standardScroll.viewport.rect.height) >
            Mathf.Max(24f, standardScroll.viewport.rect.height * .03f) :
        messages.Count > 0 && scroller != null && scroller.ScrollSize - scroller.ScrollPosition > Mathf.Max(24f, scroller.ScrollRectSize * .03f);

    public void FollowNextSentMessage() { followSentMessage = true; ScrollToBottom(); }
    public void CancelFollowSentMessage() => followSentMessage = false;

    void Awake()
    {
        if (standardScroll == null && scroller != null) scroller.Delegate = this;
        if (standardContent && standardContent.TryGetComponent<VerticalLayoutGroup>(out var group))
            rowSpacing = group.spacing;
    }

    public void SetMessages(List<TetraServer.ChatRoom.Message> newMessages)
    {
        if (standardScroll != null) { SetStandardMessages(newMessages); return; }
        // ۱. ذخیره تعداد پیام‌های قبلی برای اینکه بفهمیم چندتا پیام جدید اومده
        int oldMessageCount = messages.Count;
        bool firstLoad = oldMessageCount == 0;
        float previousPosition = scroller.ScrollPosition;
        string previousLastId = oldMessageCount > 0 ? messages[oldMessageCount - 1].Id : null;

        if (newMessages == null || newMessages.Count < oldMessageCount)
        {
            animatedIndexes.Clear();
            oldMessageCount = 0; // ریست کردن برای زمانی که وارد یه روم دیگه میشیم
        }

        messages = newMessages ?? new List<TetraServer.ChatRoom.Message>();
        heightCache.Clear();
        bool sentMessageArrived = followSentMessage && messages.Count > 0 &&
            messages[messages.Count - 1].Id != previousLastId &&
            messages[messages.Count - 1].User?.AccountId == TetraServer.AccountId;
        if (sentMessageArrived || messages.Count == 0) followSentMessage = false;

        // ۳. جادوی اصلی: اگر پیام جدیدی اضافه شده بود، اون رو از حافظه انیمیشن‌ها پاک می‌کنیم
        if (messages.Count > oldMessageCount)
        {
            for (int i = oldMessageCount; i < messages.Count; i++)
            {
                animatedIndexes.Remove(i);
            }
        }

        // Open history at the end once; subsequent updates preserve the reader's position.
        // Rebuild at the destination itself. Moving ScrollPosition after ReloadData()
        // leaves the virtualized cells built for the old viewport until another scroll event.
        if (firstLoad || sentMessageArrived) scroller.ReloadData(messages.Count > 0 ? 1f : 0f);
        else scroller.ReloadDataAtPosition(previousPosition);
    }

    public int GetNumberOfCells(EnhancedScroller scroller)
    {
        return messages.Count;
    }

    public float GetCellViewSize(EnhancedScroller scroller, int dataIndex)
    {
        if (heightCache.TryGetValue(dataIndex, out float cachedHeight))
        {
            return cachedHeight;
        }

        var msg = messages[dataIndex];
        string textContent = msg.Body ?? "";
        if (ChatStickerMessage.IsSticker(textContent)) textContent = "";

        float scrollerWidth = scroller.GetComponent<RectTransform>().rect.width;
        float maxBubbleWidth = scrollerWidth * 0.75f;
        float maxTextWidth = maxBubbleWidth - 30f;

        if (measuringText == null)
        {
            measuringText = Instantiate(messagePrefab.GetMessageTextComponent(), transform, false);
            measuringText.gameObject.name = "MessageMeasurement";
            measuringText.gameObject.SetActive(false);
            ChatEmojiCatalog.Prepare(measuringText);
        }
        Vector2 predictedSize = measuringText.GetPreferredValues(ChatEmojiCatalog.Format(textContent), maxTextWidth, 0f);

        float calculatedHeight = Mathf.Max(predictedSize.y + 80f, minCellHeight);
        if (ChatStickerMessage.IsSticker(msg.Body)) calculatedHeight = Mathf.Max(320, calculatedHeight);

        heightCache[dataIndex] = calculatedHeight;

        return calculatedHeight;
    }

    public EnhancedScrollerCellView GetCellView(EnhancedScroller scroller, int dataIndex, int cellIndex)
    {
        ChatMessageUI cellView = scroller.GetCellView(messagePrefab) as ChatMessageUI;

        var msg = messages[dataIndex];
        bool isMine = msg.User?.AccountId == TetraServer.AccountId;

        bool shouldAnimate = !animatedIndexes.Contains(dataIndex);
        if (shouldAnimate)
        {
            animatedIndexes.Add(dataIndex);
        }

        cellView.Setup(msg, isMine, shouldAnimate);
        cellView.name = $"ChatItem_{dataIndex}";

        return cellView;
    }

    public void ScrollToBottom()
    {
        if (standardScroll != null)
        { MarkStandardDirty(); standardBottom = true; RefreshStandardLayout(); return; }
        if (scroller != null && messages != null && messages.Count > 0)
        {
            scroller.JumpToDataIndex(messages.Count - 1, scrollerOffset: 1f, cellOffset: 1f);
        }
    }

    private void MarkStandardDirty()
    {
        if (!standardDirty)
        {
            standardPosition = standardContent.anchoredPosition.y;
            standardBottom = !IsAwayFromLatest;
        }
        standardDirty = true;
    }
    private void SetStandardMessages(List<TetraServer.ChatRoom.Message> incoming)
    {
        incoming ??= new List<TetraServer.ChatRoom.Message>();
        bool first = messages.Count == 0;
        string lastId = messages.Count > 0 ? messages[messages.Count - 1].Id : null;
        int dropped = FindDroppedPrefix(messages, incoming);
        int retained = messages.Count - dropped;
        if (!first && dropped == 0 && incoming.Count == retained) return;
        MarkStandardDirty();
        // The global room drops the oldest message at capacity. Preserve the reader's anchor.
        for (int i = 0; i < dropped; i++)
        {
            var slot = standardRows[0];
            standardPosition -= slot.layout.preferredHeight + rowSpacing;
            ReleaseBubble(slot);
            standardRows.RemoveAt(0);
            standardRows.Add(slot);
            slot.rect.SetAsLastSibling();
        }
        messages = incoming;
        bool own = followSentMessage && messages.Count > 0 && messages[messages.Count - 1].Id != lastId &&
            messages[messages.Count - 1].User?.AccountId == TetraServer.AccountId;
        if (first || own || retained == 0) standardBottom = true;
        if (own || messages.Count == 0) followSentMessage = false;
        for (int i = retained; i < messages.Count; i++)
        {
            if (i == standardRows.Count)
            {
                var go = new GameObject("MessageSlot", typeof(RectTransform), typeof(LayoutElement));
                go.transform.SetParent(standardContent, false);
                standardRows.Add(new MessageSlot { rect = (RectTransform)go.transform, layout = go.GetComponent<LayoutElement>() });
            }
            var slot = standardRows[i];
            slot.layout.minHeight = slot.layout.preferredHeight = ChatStickerMessage.IsSticker(messages[i]?.Body) ? 320f : 200f;
            slot.measuredWidth = 0f;
            slot.rect.gameObject.SetActive(true);
        }
        for (int i = messages.Count; i < standardRows.Count; i++) standardRows[i].rect.gameObject.SetActive(false);
    }

    private static int FindDroppedPrefix(List<TetraServer.ChatRoom.Message> previous, List<TetraServer.ChatRoom.Message> next)
    {
        if (next.Count == 0) return previous.Count;
        int start = 0;
        while (start < previous.Count && !ReferenceEquals(previous[start], next[0])) start++;
        if (previous.Count - start > next.Count) return previous.Count;
        for (int i = start; i < previous.Count; i++)
            if (!ReferenceEquals(previous[i], next[i - start])) return previous.Count;
        return start;
    }

    private void ReleaseBubble(MessageSlot slot)
    {
        if (!slot.bubble) return;
        slot.bubble.gameObject.SetActive(false);
        spareBubbles.Push(slot.bubble);
        slot.bubble = null;
    }

    private void RefreshVisibleRows()
    {
        float top = standardContent.anchoredPosition.y;
        float bottom = top + standardScroll.viewport.rect.height;
        lastScrollY = top;
        const float buffer = 340f;
        int first = 0, end = messages.Count;
        // The layout group positions slots from the top of the content.
        while (first < end && -standardRows[first].rect.offsetMin.y < top - buffer) first++;
        while (end > first && -standardRows[end - 1].rect.offsetMax.y > bottom + buffer) end--;
        for (int i = 0; i < messages.Count; i++)
            if (i < first || i >= end) ReleaseBubble(standardRows[i]);
        // Spread the first history load over several frames, newest messages first.
        int creationBudget = 2;
        for (int i = end - 1; i >= first; i--)
        {
            var slot = standardRows[i];
            if (!slot.bubble)
            {
                var msg = messages[i];
                if (msg?.User == null) continue;
                if (spareBubbles.Count == 0 && creationBudget == 0)
                {
                    lastScrollY = float.NaN;
                    break;
                }
                ChatMessageUI cell;
                if (spareBubbles.Count > 0) cell = spareBubbles.Pop();
                else
                {
                    creationBudget--;
                    cell = Instantiate(messagePrefab, slot.rect, false);
                }
                var rect = (RectTransform)cell.transform;
                rect.SetParent(slot.rect, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                cell.gameObject.SetActive(true);
                cell.Setup(msg, msg.User.AccountId == TetraServer.AccountId, false, i);
                slot.bubble = cell;
            }
            var body = slot.bubble.GetMessageTextComponent();
            float width = body.rectTransform.rect.width;
            if (width <= 0) { lastScrollY = float.NaN; continue; }
            if (Mathf.Approximately(width, slot.measuredWidth)) continue;
            slot.measuredWidth = width;
            float height = Mathf.Max(slot.layout.minHeight, body.GetPreferredValues(body.text, width, Mathf.Infinity).y + 80f);
            float delta = height - slot.layout.preferredHeight;
            if (Mathf.Abs(delta) < .1f) continue;
            MarkStandardDirty();
            if (-slot.rect.offsetMin.y <= top) standardPosition += delta;
            slot.layout.preferredHeight = height;
        }
    }
    private void LateUpdate()
    {
        if (standardScroll == null || !standardScroll.gameObject.activeInHierarchy) return;
        if ((standardScroll.viewport.rect.size - standardViewportSize).sqrMagnitude > .25f && !standardDirty)
        {
            standardPosition = standardContent.anchoredPosition.y;
            standardBottom = standardWasAtBottom;
            standardDirty = true;
        }
        if (standardDirty || !Mathf.Approximately(lastScrollY, standardContent.anchoredPosition.y))
        {
            if (standardDirty) RefreshStandardLayout();
            RefreshVisibleRows();
            if (standardDirty) RefreshStandardLayout();
        }
        standardViewportSize = standardScroll.viewport.rect.size;
        standardWasAtBottom = !IsAwayFromLatest;
    }
    private void OnRectTransformDimensionsChange()
    { if (standardScroll != null && standardContent != null) MarkStandardDirty(); }
    private void RefreshStandardLayout()
    {
        if (!standardScroll.gameObject.activeInHierarchy) return;
        lastScrollY = float.NaN;
        LayoutRebuilder.ForceRebuildLayoutImmediate(standardContent);
        if (standardContent.rect.height <= standardScroll.viewport.rect.height)
            standardContent.anchoredPosition = new Vector2(standardContent.anchoredPosition.x, 0);
        else if (standardBottom) standardScroll.verticalNormalizedPosition = 0;
        else standardContent.anchoredPosition = new Vector2(standardContent.anchoredPosition.x,
            Mathf.Clamp(standardPosition, 0, standardContent.rect.height - standardScroll.viewport.rect.height));
        standardDirty = false;
    }
}
