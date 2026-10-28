using EnhancedUI.EnhancedScroller;
using System.Collections.Generic;
using Tetra;
using TMPro;
using UnityEngine;

public class ChatScrollerController : MonoBehaviour, IEnhancedScrollerDelegate
{
    [SerializeField] private EnhancedScroller scroller;
    [SerializeField] private ChatMessageUI messagePrefab;

    [SerializeField] private float baseMessageHeight = 120f;
    [Header("Dynamic Height Settings")]
    [SerializeField] private float minCellHeight = 120f;

    private List<TetraServer.ChatRoom.Message> messages = new List<TetraServer.ChatRoom.Message>();
    private Dictionary<int, float> heightCache = new Dictionary<int, float>();
    private HashSet<int> animatedIndexes = new HashSet<int>();
    private bool followSentMessage;
    public bool IsAwayFromLatest => messages.Count > 0 && scroller != null &&
        scroller.ScrollSize - scroller.ScrollPosition > Mathf.Max(24f, scroller.ScrollRectSize * .03f);

    public void FollowNextSentMessage() { followSentMessage = true; ScrollToBottom(); }
    public void CancelFollowSentMessage() => followSentMessage = false;

    void Awake()
    {
        scroller.Delegate = this;
    }

    public void SetMessages(List<TetraServer.ChatRoom.Message> newMessages)
    {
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

        float scrollerWidth = scroller.GetComponent<RectTransform>().rect.width;
        float maxBubbleWidth = scrollerWidth * 0.75f;
        float maxTextWidth = maxBubbleWidth - 30f;

        Vector2 predictedSize = messagePrefab.GetMessageTextComponent().GetPreferredValues(textContent, maxTextWidth, 0f);

        float calculatedHeight = Mathf.Max(predictedSize.y + 80f, minCellHeight);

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
        if (scroller != null && messages != null && messages.Count > 0)
        {
            scroller.JumpToDataIndex(messages.Count - 1, scrollerOffset: 1f, cellOffset: 1f);
        }
    }
}
