using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using Tetra.Data;
using System;
using EnhancedUI.EnhancedScroller;

[RequireComponent(typeof(CanvasGroup))]
public class ChatMessageUI : EnhancedScrollerCellView
{
    [Header("Voice Chat Invite Prefab")]
    [SerializeField] private GameObject voiceInvitePanel;
    [SerializeField] private Button voiceJoinBtn;
    [SerializeField] private TextMeshProUGUI voiceOnlineCountTxt;

    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private Button messageClickButton;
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
    private CanvasGroup canvasGroup;
    private int currentDataIndex = -1;

    public TextMeshProUGUI GetMessageTextComponent() => messageText;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void Setup(TetraServer.ChatRoom.Message msg, bool isMyMessage, bool playAnimation = false, int dataIndex = -1)
    {
        if (msg == null || msg.User == null) return;

        message = msg;

        bool isSameIndex = (currentDataIndex == dataIndex && dataIndex != -1);
        currentDataIndex = dataIndex;

        if (msg.Type == "sys_voice_invite")
        {
            if (bubbleContainer != null) bubbleContainer.gameObject.SetActive(false);
            if (avatarContainer != null) avatarContainer.gameObject.SetActive(false);

            if (voiceInvitePanel != null) voiceInvitePanel.SetActive(true);
            if (voiceOnlineCountTxt != null) voiceOnlineCountTxt.text = "1";

            if (MatchVoiceController.Instance != null)
            {
                MatchVoiceController.Instance.RegisterChatInviteUI(voiceInvitePanel, voiceJoinBtn, msg.Body);
            }

            return;
        }
        else
        {
            if (voiceInvitePanel != null) voiceInvitePanel.SetActive(false);
            if (bubbleContainer != null) bubbleContainer.gameObject.SetActive(true);
        }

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

            if (avatarContainer != null)
                avatarContainer.gameObject.SetActive(!isMyMessage);

            if (!isMyMessage && avatarDatabase != null && !string.IsNullOrEmpty(msg.User.Avatar))
            {
                SetAvatarFromString(msg.User.Avatar);
            }
        }

        if (messageClickButton != null)
        {
            messageClickButton.onClick.RemoveAllListeners();

            if (!isMyMessage)
            {
                messageClickButton.enabled = true;
                messageClickButton.onClick.AddListener(OnMessageClicked);
            }
            else
            {
                messageClickButton.enabled = false;
            }
        }

        if (playAnimation)
        {
            if (!isSameIndex || !LeanTween.isTweening(bubbleRect.gameObject))
            {
                PlayAppleStyleAnimation();
            }
        }
        else
        {
            bool isCurrentlyAnimating = bubbleRect != null && LeanTween.isTweening(bubbleRect.gameObject);

            if (!isSameIndex || !isCurrentlyAnimating)
            {
                if (bubbleRect != null)
                {
                    LeanTween.cancel(bubbleRect.gameObject);
                    bubbleRect.localScale = Vector3.one;
                }
                if (canvasGroup != null) canvasGroup.alpha = 1f;
            }
        }
    }

    private void PlayAppleStyleAnimation()
    {
        if (canvasGroup == null || bubbleRect == null) return;

        // متوقف کردن انیمیشن‌های قبلی روی حباب
        LeanTween.cancel(bubbleRect.gameObject);
        LeanTween.cancel(canvasGroup.gameObject);

        // تنظیمات اولیه مینیمال
        bubbleRect.localScale = new Vector3(0.9f, 0.9f, 0.9f);
        canvasGroup.alpha = 0f;

        // زمان‌بندی کوتاه و سریع برای حس چابکی (Snappy)
        float duration = 0.35f;

        // انیمیشن تغییر سایز نرم بدون لرزش اضافه
        LeanTween.scale(bubbleRect.gameObject, Vector3.one, duration)
            .setEase(LeanTweenType.easeOutCubic);

        // فید شدن همزمان و بسیار نرم
        LeanTween.alphaCanvas(canvasGroup, 1f, duration * 0.8f)
            .setEase(LeanTweenType.easeOutQuint);
    }

    private void OnMessageClicked()
    {
        if (message != null && MessageContextMenuUI.Instance != null)
        {
            MessageContextMenuUI.Instance.OpenMenu(message, bubbleRect);
        }
    }

    private void SetAvatarFromString(string avatarDataString)
    {
        string avatarKey = "Avatar01"; 

        if (!string.IsNullOrEmpty(avatarDataString) && avatarDataString != "{}" && avatarDataString != "null")
        {
            try
            {
                if (avatarDataString.Trim().StartsWith("{"))
                {
                    FlexData fd = FlexData.Parse(avatarDataString);
                    string parsedAvatar = fd["Appearance"]["Selected"].asString;

                    if (!string.IsNullOrEmpty(parsedAvatar))
                    {
                        avatarKey = parsedAvatar;
                    }
                }
                else
                {
                    avatarKey = avatarDataString.Trim();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ChatMessageUI] Failed to parse avatar data: {e.Message}");
            }
        }

        SetAvatar(avatarKey);
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
        {
            avatarImage.sprite = sprite;
        }
    }

    private string GetRelativeTime(TimeSpan timeSpan)
    {
        double totalMinutes = Math.Abs(timeSpan.TotalMinutes);
        double totalHours = Math.Abs(timeSpan.TotalHours);
        double totalDays = Math.Abs(timeSpan.TotalDays);

        int mins = (int)totalMinutes;
        int hours = (int)totalHours;
        int days = (int)totalDays;

        if (mins < 1) return "همین الان";
        if (mins < 60) return $"{mins} دقیقه پیش";
        if (hours < 24) return $"{hours} ساعت پیش";
        if (days < 7) return $"{days} روز پیش";

        return "خیلی وقت پیش";
    }

    public void ResetToDefault()
    {
        currentDataIndex = -1;
        if (usernameText != null) usernameText.text = "";
        if (messageText != null) messageText.text = "";
        if (timeText != null) timeText.text = "";

        if (avatarImage != null) avatarImage.gameObject.SetActive(false);
        if (messageClickButton != null) messageClickButton.enabled = false;
    }
}