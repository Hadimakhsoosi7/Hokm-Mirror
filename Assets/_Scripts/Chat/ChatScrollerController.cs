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

    void Awake()
    {
        scroller.Delegate = this;
    }

    public void SetMessages(List<TetraServer.ChatRoom.Message> newMessages)
    {
        messages = newMessages ?? new List<TetraServer.ChatRoom.Message>();
        heightCache.Clear();

        scroller.ReloadData();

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

        cellView.Setup(msg, isMine);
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