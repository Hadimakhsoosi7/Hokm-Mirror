using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System;

public class ChatMessageUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private Button reportButton;
    [SerializeField] private Image avatarImage;
    [SerializeField] private RectTransform bubbleRect;

    [Header("Avatar")]
    [SerializeField] private AvatarDatabase avatarDatabase;

    [Header("Size Settings")]
    [SerializeField] private float padding = 20f;
    [SerializeField] private float minHeight = 80f;
    [SerializeField] private float headerFooterHeight = 45f;

    [Header("Bubble Settings")]
    [SerializeField] private float bubbleWidthPercent = 0.75f;
    [SerializeField] private float sideMargin = 20f;

    [Header("Colors")]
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

        // رنگ
        if (bubbleRect.TryGetComponent<Image>(out var bgImage))
            bgImage.color = isMyMessage ? myMessageColor : normalColor;

        // راست / چپ
        AlignBubble(isMyMessage);

        // تنظیم alignment متن
        usernameText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        messageText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        timeText.alignment = isMyMessage ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;

        // آواتار
        if (avatarImage != null)
        {
            avatarImage.gameObject.SetActive(!isMyMessage);

            if (!isMyMessage && avatarDatabase != null && !string.IsNullOrEmpty(msg.User.Avatar))
            {
                Sprite sprite = avatarDatabase.GetSprite(msg.User.Avatar);
                if (sprite != null)
                    avatarImage.sprite = sprite;
            }
        }

        // دکمه ریپورت
        reportButton.onClick.RemoveAllListeners();
        reportButton.onClick.AddListener(OnReportClicked);
        reportButton.gameObject.SetActive(!isMyMessage);

        // سایز
        StartCoroutine(ResizeNextFrame());
    }

    private void AlignBubble(bool isMyMessage)
    {
        float parentWidth = rectTransform.rect.width;
        if (parentWidth <= 0)
        {
            parentWidth = ((RectTransform)rectTransform.parent).rect.width;
        }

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

    private System.Collections.IEnumerator ResizeNextFrame()
    {
        yield return null;

        messageText.ForceMeshUpdate();
        float textHeight = messageText.preferredHeight;

        float totalHeight = Mathf.Max(minHeight, textHeight + headerFooterHeight + padding);
        rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, totalHeight);
    }

    private string GetRelativeTime(TimeSpan timeSpan)
    {
        double totalMinutes = timeSpan.TotalMinutes;
        double totalHours = timeSpan.TotalHours;
        double totalDays = timeSpan.TotalDays;

        if (totalMinutes < 1)
            return "همین الان";
        else if (totalMinutes < 2)
            return "۱ دقیقه پیش";
        else if (totalMinutes < 60)
            return $"{ToPersianNumber((int)totalMinutes)} دقیقه پیش";
        else if (totalHours < 2)
            return "۱ ساعت پیش";
        else if (totalHours < 24)
            return $"{ToPersianNumber((int)totalHours)} ساعت پیش";
        else if (totalDays < 2)
            return "۱ روز پیش";
        else if (totalDays < 7)
            return $"{ToPersianNumber((int)totalDays)} روز پیش";
        else
            return "خیلی وقت پیش";
    }

    private string ToPersianNumber(int number)
    {
        string result = "";
        string numStr = number.ToString();
        foreach (char c in numStr)
        {
            result += (char)('۰' + (c - '0'));
        }
        return result;
    }

    private void OnReportClicked()
    {
        ChatRoomManager.Instance.ReportMessage(message, () =>
        {
            Debug.Log("Message reported");
        });
    }
}
