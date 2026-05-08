using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System;
using System.Collections;
using EnhancedUI.EnhancedScroller;
public class ChatMessageUI : EnhancedScrollerCellView
{
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private Button reportButton;
    [SerializeField] private Image avatarImage;
    [SerializeField] private RectTransform bubbleRect;

    [Header("Alignment")]
    [SerializeField] private RectTransform avatarContainer;
    [SerializeField] private RectTransform bubbleContainer;

    [SerializeField] private AvatarDatabase avatarDatabase;

    [SerializeField] private float bubbleWidthPercent = 0.75f;
    [SerializeField] private float sideMargin = 20f;
    [SerializeField] private float bubbleSpacing = 8f;

    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.05f);
    [SerializeField] private Color myMessageColor = new Color(0.2f, 0.6f, 1f, 0.15f);

    private TetraServer.ChatRoom.Message message;
    private RectTransform rectTransform;
    public TextMeshProUGUI GetMessageTextComponent() => messageText;
    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    public void Setup(TetraServer.ChatRoom.Message msg, bool isMyMessage)
    {
        if (msg == null || msg.User == null) return;

        message = msg;

        if (usernameText != null)
        {
            usernameText.text = msg.User.Nickname ?? "Unknown";
            usernameText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        if (messageText != null)
        {
            messageText.text = msg.Body ?? "";
            messageText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        if (timeText != null)
        {
            timeText.text = GetRelativeTime(msg.TimeSpan);
            timeText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        if (bubbleRect != null && bubbleRect.TryGetComponent<Image>(out var bgImage))
        {
            bgImage.color = isMyMessage ? myMessageColor : normalColor;
        }

        if (avatarImage != null)
        {
            avatarImage.gameObject.SetActive(!isMyMessage);

            if (!isMyMessage && avatarDatabase != null && !string.IsNullOrEmpty(msg.User.Avatar))
            {
                var sprite = avatarDatabase.GetSprite(msg.User.Avatar);
                if (sprite != null) avatarImage.sprite = sprite;
            }
        }

        if (reportButton != null)
        {
            reportButton.onClick.RemoveAllListeners();
            reportButton.onClick.AddListener(OnReportClicked);
            reportButton.gameObject.SetActive(!isMyMessage);
        }

        // نکته: در EnhancedScroller نیازی به RebuildLayout در فریم بعدی نیست 
        // چون خود اسکرولر سایزها را مدیریت میکند. اما اگر ContentSizeFitter داری،
        // میتوانی متد Rebuild را در صورت نیاز اینجا صدا بزنی.
    }

    private string GetRelativeTime(TimeSpan timeSpan)
    {
        double totalMinutes = Math.Abs(timeSpan.TotalMinutes);
        double totalHours = Math.Abs(timeSpan.TotalHours);
        double totalDays = Math.Abs(timeSpan.TotalDays);

        int mins = (int)totalMinutes;
        int hours = (int)totalHours;
        int days = (int)totalDays;

        if (mins < 1)
            return "همین الان";

        if (mins < 60)
            return mins == 1 ? "۱ دقیقه پیش" : $"{ToPersianNumber(mins)} دقیقه پیش";

        if (hours < 24)
            return hours == 1 ? "۱ ساعت پیش" : $"{ToPersianNumber(hours)} ساعت پیش";

        if (days < 7)
            return days == 1 ? "۱ روز پیش" : $"{ToPersianNumber(days)} روز پیش";

        return "خیلی وقت پیش";
    }

    private string ToPersianNumber(int number)
    {
        string result = "";
        string numStr = number.ToString();
        foreach (char c in numStr)
            result += (char)('۰' + (c - '0'));
        return result;
    }

    private void OnReportClicked()
    {
        if (ChatRoomManager.Instance != null && message != null)
            ChatRoomManager.Instance.ReportMessage(message);
    }

    public void ResetToDefault()
    {
        if (usernameText != null) usernameText.text = "";
        if (messageText != null) messageText.text = "";
        if (timeText != null) timeText.text = "";

        if (avatarImage != null) avatarImage.gameObject.SetActive(false);
        if (reportButton != null) reportButton.gameObject.SetActive(false);
    }
}