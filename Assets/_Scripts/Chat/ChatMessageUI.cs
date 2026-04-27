using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System;

public class ChatMessageUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private Button reportButton;
    [SerializeField] private Image avatarImage;
    [SerializeField] private RectTransform bubbleRect;

    [SerializeField] private AvatarDatabase avatarDatabase;

    [SerializeField] private float bubbleWidthPercent = 0.75f;
    [SerializeField] private float sideMargin = 20f;

    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.05f);
    [SerializeField] private Color myMessageColor = new Color(0.2f, 0.6f, 1f, 0.15f);

    private TetraServer.ChatRoom.Message message;
    private RectTransform rectTransform;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    public void Setup(TetraServer.ChatRoom.Message msg, bool isMyMessage)
    {
        message = msg;

        usernameText.text = msg.User.Nickname;
        messageText.text = msg.Body;
        timeText.text = GetRelativeTime(msg.TimeSpan);

        if (bubbleRect.TryGetComponent<Image>(out var bgImage))
            bgImage.color = isMyMessage ? myMessageColor : normalColor;

        AlignBubble(isMyMessage);

        usernameText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        messageText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        timeText.alignment = isMyMessage ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;

        if (avatarImage != null)
        {
            avatarImage.gameObject.SetActive(!isMyMessage);

            if (!isMyMessage && avatarDatabase != null && !string.IsNullOrEmpty(msg.User.Avatar))
            {
                var sprite = avatarDatabase.GetSprite(msg.User.Avatar);
                if (sprite != null)
                    avatarImage.sprite = sprite;
            }
        }

        reportButton.onClick.RemoveAllListeners();
        reportButton.onClick.AddListener(OnReportClicked);
        reportButton.gameObject.SetActive(!isMyMessage);

        LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    private void AlignBubble(bool isMyMessage)
    {
        float parentWidth = ((RectTransform)rectTransform.parent).rect.width;
        float bubbleWidth = parentWidth * bubbleWidthPercent;

        if (isMyMessage)
        {
            bubbleRect.anchorMin = new Vector2(1, 0);
            bubbleRect.anchorMax = new Vector2(1, 1);
            bubbleRect.pivot = new Vector2(1, 0.5f);
            bubbleRect.offsetMin = new Vector2(-bubbleWidth, 0);
            bubbleRect.offsetMax = new Vector2(-sideMargin, 0);
        }
        else
        {
            bubbleRect.anchorMin = new Vector2(0, 0);
            bubbleRect.anchorMax = new Vector2(0, 1);
            bubbleRect.pivot = new Vector2(0, 0.5f);
            bubbleRect.offsetMin = new Vector2(sideMargin, 0);
            bubbleRect.offsetMax = new Vector2(bubbleWidth, 0);
        }
    }

    private string GetRelativeTime(TimeSpan timeSpan)
    {
        double totalMinutes = timeSpan.TotalMinutes;
        double totalHours = timeSpan.TotalHours;
        double totalDays = timeSpan.TotalDays;

        if (totalMinutes < 1) return "همین الان";
        if (totalMinutes < 2) return "۱ دقیقه پیش";
        if (totalMinutes < 60) return $"{ToPersianNumber((int)totalMinutes)} دقیقه پیش";
        if (totalHours < 2) return "۱ ساعت پیش";
        if (totalHours < 24) return $"{ToPersianNumber((int)totalHours)} ساعت پیش";
        if (totalDays < 2) return "۱ روز پیش";
        if (totalDays < 7) return $"{ToPersianNumber((int)totalDays)} روز پیش";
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
        ChatRoomManager.Instance.ReportMessage(message);
    }
}