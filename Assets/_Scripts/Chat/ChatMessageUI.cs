using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System;
using System.Collections;

public class ChatMessageUI : MonoBehaviour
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

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    void OnEnable()
    {
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(RebuildLayoutNextFrame());
        }
    }

    public void Setup(TetraServer.ChatRoom.Message msg, bool isMyMessage)
    {
        if (msg == null || msg.User == null)
        {
            Debug.LogWarning("ChatMessageUI.Setup: Message or User is null");
            return;
        }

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

        if (bubbleRect != null)
        {
            if (bubbleRect.TryGetComponent<Image>(out var bgImage))
                bgImage.color = isMyMessage ? myMessageColor : normalColor;
        }

        //AlignBubble(isMyMessage);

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

        if (reportButton != null)
        {
            reportButton.onClick.RemoveAllListeners();
            reportButton.onClick.AddListener(OnReportClicked);
            reportButton.gameObject.SetActive(!isMyMessage);
        }

        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(RebuildLayoutNextFrame());
        }
    }

    /*private void AlignBubble(bool isMyMessage)
    {
        if (bubbleRect == null || rectTransform == null) return;
        if (rectTransform.parent == null) return;

        RectTransform parentRect = rectTransform.parent as RectTransform;
        if (parentRect == null) return;

        float parentWidth = parentRect.rect.width;
        float bubbleWidth = parentWidth * bubbleWidthPercent;

        Vector2 currentSize = bubbleRect.sizeDelta;

        if (bubbleContainer != null)
        {
            bubbleContainer.anchorMin = new Vector2(0, 0);
            bubbleContainer.anchorMax = new Vector2(1, 1);
            bubbleContainer.pivot = new Vector2(0.5f, 0.5f);
            bubbleContainer.offsetMin = new Vector2(0, 0);
            bubbleContainer.offsetMax = new Vector2(0, 0);

            if (isMyMessage)
            {
                bubbleRect.anchorMin = new Vector2(1, 0.5f);
                bubbleRect.anchorMax = new Vector2(1, 0.5f);
                bubbleRect.pivot = new Vector2(1, 0.5f);
                bubbleRect.sizeDelta = new Vector2(bubbleWidth, currentSize.y);
                bubbleRect.anchoredPosition = new Vector2(-sideMargin, 0);
            }
            else
            {
                bubbleRect.anchorMin = new Vector2(0, 0.5f);
                bubbleRect.anchorMax = new Vector2(0, 0.5f);
                bubbleRect.pivot = new Vector2(0, 0.5f);
                bubbleRect.sizeDelta = new Vector2(bubbleWidth, currentSize.y);
                bubbleRect.anchoredPosition = new Vector2(sideMargin, 0);
            }
        }
        else
        {
            bubbleRect.sizeDelta = new Vector2(bubbleWidth, currentSize.y);
        }
    }*/

    private IEnumerator RebuildLayoutNextFrame()
    {
        yield return new WaitForEndOfFrame();

        if (this == null || !gameObject.activeInHierarchy) yield break;

        if (bubbleRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleRect);
        if (rectTransform != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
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