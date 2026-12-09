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
    private readonly List<ChatMessageUI> standardRows = new List<ChatMessageUI>();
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
        bool first = messages.Count == 0;
        string lastId = messages.Count > 0 ? messages[messages.Count - 1].Id : null;
        int unchangedCount = messages.Count;
        if (incoming == null || incoming.Count <= unchangedCount) unchangedCount = 0;
        for (int i = 0; i < unchangedCount; i++)
            if (!ReferenceEquals(messages[i], incoming[i])) { unchangedCount = 0; break; }
        MarkStandardDirty();
        messages = incoming ?? new List<TetraServer.ChatRoom.Message>();
        bool own = followSentMessage && messages.Count > 0 && messages[messages.Count - 1].Id != lastId &&
            messages[messages.Count - 1].User?.AccountId == TetraServer.AccountId;
        if (first || own) standardBottom = true;
        if (own || messages.Count == 0) followSentMessage = false;
        for (int i = unchangedCount; i < messages.Count; i++)
        {
            if (i == standardRows.Count)
            {
                var cell = Instantiate(messagePrefab, standardContent, false);
                var row = cell.gameObject.AddComponent<Hokm.Clans.ClanListItemView>();
                cell.BindClanRow(row);
                if (!cell.TryGetComponent<LayoutElement>(out var layout)) layout = cell.gameObject.AddComponent<LayoutElement>();
                layout.minHeight = layout.preferredHeight = 200;
                row.LayoutChanged = MarkStandardDirty;
                standardRows.Add(cell);
            }
            var msg = messages[i];
            standardRows[i].gameObject.SetActive(true);
            standardRows[i].Setup(msg, msg.User?.AccountId == TetraServer.AccountId, false, i);
        }
        for (int i = messages.Count; i < standardRows.Count; i++) standardRows[i].gameObject.SetActive(false);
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
        if (standardDirty) RefreshStandardLayout();
        standardViewportSize = standardScroll.viewport.rect.size;
        standardWasAtBottom = !IsAwayFromLatest;
    }
    private void OnRectTransformDimensionsChange()
    { if (standardScroll != null && standardContent != null) MarkStandardDirty(); }
    private void RefreshStandardLayout()
    {
        if (!standardScroll.gameObject.activeInHierarchy) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(standardContent);
        if (standardContent.rect.height <= standardScroll.viewport.rect.height)
            standardContent.anchoredPosition = new Vector2(standardContent.anchoredPosition.x, 0);
        else if (standardBottom) standardScroll.verticalNormalizedPosition = 0;
        else standardContent.anchoredPosition = new Vector2(standardContent.anchoredPosition.x,
            Mathf.Clamp(standardPosition, 0, standardContent.rect.height - standardScroll.viewport.rect.height));
        standardDirty = false;
    }
}
