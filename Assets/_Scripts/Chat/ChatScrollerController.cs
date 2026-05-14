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

    void Awake()
    {
        scroller.Delegate = this;
    }

    public void SetMessages(List<TetraServer.ChatRoom.Message> newMessages)
    {
        // ۱. ذخیره تعداد پیام‌های قبلی برای اینکه بفهمیم چندتا پیام جدید اومده
        int oldMessageCount = messages.Count;

        if (newMessages == null || newMessages.Count < oldMessageCount)
        {
            animatedIndexes.Clear();
            oldMessageCount = 0; // ریست کردن برای زمانی که وارد یه روم دیگه میشیم
        }

        messages = newMessages ?? new List<TetraServer.ChatRoom.Message>();
        heightCache.Clear();

        // ۲. آپدیت کردن اسکرولر (اینجا پیام جدید موقتاً انیمیشن می‌خوره)
        scroller.ReloadData();

        // ۳. جادوی اصلی: اگر پیام جدیدی اضافه شده بود، اون رو از حافظه انیمیشن‌ها پاک می‌کنیم
        if (messages.Count > oldMessageCount)
        {
            for (int i = oldMessageCount; i < messages.Count; i++)
            {
                animatedIndexes.Remove(i);
            }
        }

        // ۴. پرش به پیام آخر (حالا چون پیام جدید از حافظه پاک شده، اینجا با قدرت و ۱۰۰٪ انیمیشن می‌خوره!)
        if (messages.Count > 0)
        {
            scroller.JumpToDataIndex(messages.Count - 1, scrollerOffset: 1f, cellOffset: 1f);
        }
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