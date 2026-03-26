using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using Tetra.Data;
using System;
using Newtonsoft.Json.Linq;

public class ChatMessageUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private Button messageButton;
    [SerializeField] private RectTransform bubbleRect;

    [Header("Avatar")]
    [SerializeField] private AvatarDatabase avatarDatabase;

    private TetraServer.ChatRoom.Message message;
    private RectTransform rectTransform;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    public void Setup(TetraServer.ChatRoom.Message msg, bool isMine)
    {
        message = msg;

        usernameText.text = msg.User.Nickname;
        messageText.text = msg.Body;
        timeText.text = GetRelativeTime(msg.TimeSpan);

        // راست چپ کردن
        AlignMessage(isMine);

        if (avatarImage != null)
        {
            if (isMine)
            {
                avatarImage.gameObject.SetActive(false);
            }
            else
            {
                avatarImage.gameObject.SetActive(true);
                LoadAvatar(msg.User.Avatar);
            }
        }

        if (messageButton != null)
        {
            messageButton.onClick.RemoveAllListeners();
            messageButton.onClick.AddListener(OnMessageClicked);
        }
    }

    private void AlignMessage(bool isMine)
    {
        if (bubbleRect == null) return;

        if (isMine)
        {
            // راست
            bubbleRect.anchorMin = new Vector2(1, 0.5f);
            bubbleRect.anchorMax = new Vector2(1, 0.5f);
            bubbleRect.pivot = new Vector2(1, 0.5f);

            usernameText.alignment = TextAlignmentOptions.Right;
            messageText.alignment = TextAlignmentOptions.Right;
            timeText.alignment = TextAlignmentOptions.Right;
        }
        else
        {
            // چپ
            bubbleRect.anchorMin = new Vector2(0, 0.5f);
            bubbleRect.anchorMax = new Vector2(0, 0.5f);
            bubbleRect.pivot = new Vector2(0, 0.5f);

            usernameText.alignment = TextAlignmentOptions.Left;
            messageText.alignment = TextAlignmentOptions.Left;
            timeText.alignment = TextAlignmentOptions.Left;
        }
    }

    private void OnMessageClicked()
    {
        ChatRoomManager.Instance?.ShowMessageMenu(
            () => OnReportClicked(),
            () => OnProfileClicked()
        );
    }

    private void LoadAvatar(FlexData avatarData)
    {
        if (avatarData == null || avatarImage == null || avatarDatabase == null) return;

        string avatarKey = GetAvatarKey(avatarData);
        if (string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
        {
            avatarImage.sprite = sprite;
        }
    }

    private string GetAvatarKey(FlexData avatarData)
    {
        var json = avatarData.ToJObject();
        foreach (var prop in json.Properties())
        {
            if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
            {
                return prop.Name;
            }
        }
        return null;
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
        foreach (char c in number.ToString()) result += (char)('۰' + (c - '0'));
        return result;
    }

    private void OnReportClicked()
    {
        ChatRoomManager.Instance?.ReportMessage(message, () =>
        {
            Debug.Log("Message reported");
        });
    }

    private void OnProfileClicked()
    {
        Debug.Log($"Profile opened: {message.User.Nickname}");
    }
}
