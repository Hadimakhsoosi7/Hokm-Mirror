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

    void Awake()
    {
        scroller.Delegate = this;
    }

    public void SetMessages(List<TetraServer.ChatRoom.Message> newMessages)
    {
        messages = newMessages ?? new List<TetraServer.ChatRoom.Message>();

        scroller.ReloadData();

        if (messages.Count > 0)
        {
            // تغییرات اینجاست: 
            // scrollerOffset = 1f (یعنی پایین اسکرولر)
            // cellOffset = 1f (یعنی پایین سلول پیام)
            scroller.JumpToDataIndex(messages.Count - 1, scrollerOffset: 1f, cellOffset: 1f);
        }
    }

    public int GetNumberOfCells(EnhancedScroller scroller)
    {
        return messages.Count;
    }

    public float GetCellViewSize(EnhancedScroller scroller, int dataIndex)
    {
        var msg = messages[dataIndex];
        string textContent = msg.Body ?? "";

        float scrollerWidth = scroller.GetComponent<RectTransform>().rect.width;
        float maxBubbleWidth = scrollerWidth * 0.75f;
        float maxTextWidth = maxBubbleWidth - 30f;

        TextMeshProUGUI tmpComponent = messagePrefab.GetMessageTextComponent();
        Vector2 predictedSize = tmpComponent.GetPreferredValues(textContent, maxTextWidth, 0f);

        float textHeight = predictedSize.y;
        float extraPadding = 80f;

        // ۱. ارتفاع کل را حساب می‌کنیم
        float calculatedHeight = textHeight + extraPadding;

        // ۲. جادوی حداقل ارتفاع: هر کدام که بزرگتر بود را برمی‌گرداند
        return Mathf.Max(calculatedHeight, minCellHeight);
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
}