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
    [Header("Message Info")]
    [SerializeField] private Image BackgroundImage;
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI usernameText_Outline;
    [SerializeField] private TextMeshProUGUI usernameText_Gold;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private Button messageClickButton;
    [SerializeField] private Image avatarImage;
    [SerializeField] private RectTransform bubbleRect;
    [SerializeField] private Sprite NormalBackgroundImage;
    [SerializeField] private Sprite GoldenBackgroundImage;

    [Header("Invite Feature")]
    [SerializeField] private Button joinInviteButton; 
    [SerializeField] private GameObject inviteIcon;

    [Header("Alignment")]
    [SerializeField] private RectTransform avatarContainer;
    [SerializeField] private RectTransform bubbleContainer;

    [SerializeField] private AvatarDatabase avatarDatabase;

    [SerializeField] private float bubbleWidthPercent = 0.75f;
    [SerializeField] private float sideMargin = 20f;
    [SerializeField] private float bubbleSpacing = 8f;

    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.05f);
    [SerializeField] private Color myMessageColor = new Color(0.2f, 0.6f, 1f, 0.15f);
    [SerializeField] private Color inviteColor = new Color(1f, 0.8f, 0.2f, 0.2f);

    private TetraServer.ChatRoom.Message message;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private int currentDataIndex = -1;
    private GameObject stickerImage;
    private RawImage stickerRawImage;

    private void SetSticker(string body)
    {
        bool placeholder = body == ChatStickerMessage.LegacyPlaceholder;
        bool known = ChatStickerMessage.TryParse(body, out int stickerId) &&
            ChatStickerCatalog.TryGet(stickerId, out _, out _, out _);
        bool visible = placeholder || known;
        if (visible && stickerImage == null)
        {
            var prefab = Resources.Load<GameObject>("ChatStickerPlaceholder");
            if (prefab != null)
            {
                stickerImage = Instantiate(prefab, messageText.transform.parent, false);
                var stickerRect = (RectTransform)stickerImage.transform;
                stickerRect.anchorMin = stickerRect.anchorMax = new Vector2(.5f, .45f);
                var image = stickerImage.GetComponent<Image>();
                if (image != null) image.enabled = false;
                var graphic = new GameObject("Sticker", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                graphic.transform.SetParent(stickerImage.transform, false);
                var rawRect = (RectTransform)graphic.transform;
                rawRect.anchorMin = Vector2.zero; rawRect.anchorMax = Vector2.one;
                rawRect.offsetMin = rawRect.offsetMax = Vector2.zero;
                stickerRawImage = graphic.GetComponent<RawImage>();
                stickerRawImage.raycastTarget = false;
            }
        }
        if (stickerImage != null)
        {
            stickerImage.SetActive(visible);
            if (visible)
            {
                var raw = stickerRawImage;
                raw.texture = null; raw.uvRect = new Rect(0, 0, 1, 1);
                if (known && ChatStickerCatalog.TryGet(stickerId, out _, out var texture, out var uv))
                { raw.texture = texture; raw.uvRect = uv; }
            }
        }
        messageText.gameObject.SetActive(!visible);
    }

    public TextMeshProUGUI GetMessageTextComponent() => messageText;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        // Names and messages belong to players and must not be translated.
        foreach (var text in new[] { usernameText, usernameText_Outline, usernameText_Gold, messageText })
            if (text != null && text.GetComponent<RTLLocalizationStudio.LocalizationIgnore>() == null)
                text.gameObject.AddComponent<RTLLocalizationStudio.LocalizationIgnore>();
    }

    public void Setup(TetraServer.ChatRoom.Message msg, bool isMyMessage, bool playAnimation = false, int dataIndex = -1)
    {
        if (msg == null || msg.User == null) return;
        SetSticker(msg.Body);

        message = msg;
        bool isSameIndex = (currentDataIndex == dataIndex && dataIndex != -1);
        currentDataIndex = dataIndex;

        bool isInvite = !string.IsNullOrEmpty(msg.Body) && msg.Body.StartsWith("[INVITE]:");
        string inviteCode = "";

        if (isInvite)
        {
            inviteCode = msg.Body.Replace("[INVITE]:", "");
        }

        if (usernameText != null &&  usernameText_Outline != null && usernameText_Gold != null)
        {
            usernameText.text = msg.User.Nickname ?? "Unknown";
            usernameText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;

            usernameText_Outline.text = msg.User.Nickname ?? "Unknown";
            usernameText_Outline.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;

            usernameText_Gold.text = msg.User.Nickname ?? "Unknown";
            usernameText_Gold.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;

            bool isPremiumMsg = !string.IsNullOrEmpty(msg.Type) && msg.Type == "golden";

            if (GoldenBackgroundImage != null)
            {
                Color whitecolor = new Color(1f, 1f, 1f, 1f);
                Color blackcolor = new Color(0f, 0f, 0f, 1f);

                usernameText_Outline.gameObject.SetActive(isPremiumMsg);
                usernameText_Gold.gameObject.SetActive(isPremiumMsg);
                usernameText.gameObject.SetActive(!isPremiumMsg);

                if (isPremiumMsg)
                {
                    BackgroundImage.sprite = GoldenBackgroundImage;
                    messageText.color = whitecolor;
                    timeText.color = whitecolor;
                }
                else
                {
                    BackgroundImage.sprite = NormalBackgroundImage;
                    messageText.color = blackcolor;
                    timeText.color = blackcolor;
                }
            }
        }

        if (messageText != null)
        {
            ChatEmojiCatalog.Prepare(messageText);
            messageText.text = isInvite ? "" : ChatEmojiCatalog.Format(msg.Body);
            messageText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        if (joinInviteButton != null)
        {
            if (isInvite)
            {
                joinInviteButton.gameObject.SetActive(true);
                joinInviteButton.onClick.RemoveAllListeners();

                if (!isMyMessage)
                {
                    joinInviteButton.interactable = true;
                    joinInviteButton.onClick.AddListener(() => {
                        if (FriendlyMatchUIManager.Instance != null)
                            FriendlyMatchUIManager.Instance.JoinFromInvite(inviteCode);
                    });
                }
                else
                {
                    joinInviteButton.interactable = false;
                }
            }
            else
            {
                joinInviteButton.gameObject.SetActive(false);
            }
        }

        if (inviteIcon != null)
        {
            inviteIcon.SetActive(isInvite);
        }

        if (timeText != null)
        {
            timeText.text = GetRelativeTime(msg.TimeSpan);
            timeText.alignment = isMyMessage ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        if (bubbleRect != null && bubbleRect.TryGetComponent<Image>(out var bgImage))
        {
            bgImage.color = isInvite ? inviteColor : (isMyMessage ? myMessageColor : normalColor);
        }

        if (avatarImage != null)
        {
            avatarImage.gameObject.SetActive(!isMyMessage);

            if (avatarContainer != null)
                avatarContainer.gameObject.SetActive(!isMyMessage);

            if (!isMyMessage && avatarDatabase != null)
            {
                SetAvatarFromString(msg.User.Avatar);
            }
        }

        if (messageClickButton != null)
        {
            messageClickButton.onClick.RemoveAllListeners();

            EnableMessageClick();
            messageClickButton.onClick.AddListener(OnMessageClicked);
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

    // Clan chat uses this same prefab and its authored fonts, bubble, avatar and spacing.
    public void BindClanRow(Hokm.Clans.ClanListItemView row)
    {
        row.ChatStyle = this;
        row.Heading = usernameText; row.Body = messageText; row.Timestamp = timeText;
        row.Background = BackgroundImage; row.UseContextMenu = true;
        row.FlexibleMessageHeight = true;
    }

    public void SetClanAvatar(string avatar) => SetAvatarFromString(avatar);

    public bool SetClanInvite(bool canJoin, Action join)
    {
        if (joinInviteButton == null) return false;
        messageText.text = "";
        joinInviteButton.gameObject.SetActive(true);
        joinInviteButton.onClick.RemoveAllListeners();
        joinInviteButton.interactable = canJoin;
        joinInviteButton.onClick.AddListener(() => join?.Invoke());
        if (inviteIcon != null) inviteIcon.SetActive(true);
        if (bubbleRect != null && bubbleRect.TryGetComponent<Image>(out var bubble))
            bubble.color = inviteColor;
        return true;
    }

    private void EnableMessageClick()
    {
        if (messageClickButton == null) return;
        messageClickButton.enabled = true;
        messageClickButton.interactable = true;
        if (messageClickButton.targetGraphic != null) messageClickButton.targetGraphic.raycastTarget = true;
        var group = GetComponent<CanvasGroup>();
        group.interactable = true; group.blocksRaycasts = true;
    }

    public void SetupClan(string author, string body, bool mine, bool golden, Action clicked)
    {
        SetSticker(body);
        message = null;
        usernameText.text = author;
        usernameText_Outline.text = usernameText_Gold.text = author;
        usernameText.gameObject.SetActive(!golden);
        usernameText_Outline.gameObject.SetActive(golden);
        usernameText_Gold.gameObject.SetActive(golden);
        foreach (var text in new[] { usernameText, usernameText_Outline, usernameText_Gold, messageText, timeText })
            text.alignment = mine ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        BackgroundImage.sprite = golden ? GoldenBackgroundImage : NormalBackgroundImage;
        BackgroundImage.color = Color.white;
        ChatEmojiCatalog.Prepare(messageText);
        messageText.text = ChatEmojiCatalog.Format(body);
        messageText.color = timeText.color = golden ? Color.white : Color.black;
        if (bubbleRect != null && bubbleRect.TryGetComponent<Image>(out var clanBubble))
            clanBubble.color = mine ? myMessageColor : normalColor;
        if (joinInviteButton != null) joinInviteButton.gameObject.SetActive(false);
        if (inviteIcon != null) inviteIcon.SetActive(false);
        if (avatarContainer != null) avatarContainer.gameObject.SetActive(!mine);
        if (avatarImage != null)
        {
            avatarImage.gameObject.SetActive(!mine);
            if (!mine && avatarDatabase != null) SetAvatar("Avatar01");
        }
        if (messageClickButton != null)
        {
            EnableMessageClick();
            messageClickButton.onClick.RemoveAllListeners();
            messageClickButton.onClick.AddListener(() => clicked?.Invoke());
        }
        if (bubbleRect != null) bubbleRect.localScale = Vector3.one;
        GetComponent<CanvasGroup>().alpha = 1;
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
                GameLog.LogWarning($"[ChatMessageUI] Failed to parse avatar data: {e.Message}");
            }
        }

        SetAvatar(avatarKey);
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        avatarImage.sprite = sprite != null ? sprite : avatarDatabase.GetSprite("Avatar01");
    }

    public static string GetRelativeTime(TimeSpan timeSpan)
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
