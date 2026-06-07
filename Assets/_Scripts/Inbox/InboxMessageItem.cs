using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;
using RTLTMPro;
using System;

public class InboxMessageItem : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private RTLTextMeshPro senderNameText;
    [SerializeField] private RTLTextMeshPro messagePreviewText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private GameObject unreadBadge;
    [SerializeField] private AvatarDatabase avatarDatabase;

    private InboxMessage currentMessage;
    private InboxUIManager uiManager;

    public void Setup(InboxMessage msg, InboxUIManager manager)
    {
        currentMessage = msg;
        uiManager = manager;

        if (senderNameText != null)
            senderNameText.text = msg.subject;

        if (messagePreviewText != null)
            messagePreviewText.text = msg.body;

        if (unreadBadge != null)
            unreadBadge.SetActive(!msg.isRead);

        // خواندن دیتای آواتار از نوتیفیکیشن
        if (msg.flexData != null)
        {
            string avatarDataString = msg.flexData["AvatarData"].asString;
            SetAvatarFromString(avatarDataString);
        }
    }

    // استفاده از منطق هوشمند شما برای پارس کردن آواتار
    private void SetAvatarFromString(string avatarDataString)
    {
        string avatarKey = "Avatar01"; // مقدار پیش‌فرض

        if (!string.IsNullOrEmpty(avatarDataString) && avatarDataString != "{}" && avatarDataString != "null")
        {
            try
            {
                if (avatarDataString.Trim().StartsWith("{"))
                {
                    FlexData fd = FlexData.Parse(avatarDataString);
                    string parsedAvatar = fd["Appearance"]["Selected"].asString;

                    if (!string.IsNullOrEmpty(parsedAvatar))
                        avatarKey = parsedAvatar;
                }
                else
                {
                    avatarKey = avatarDataString.Trim();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[InboxMessageItem] Failed to parse avatar data: {e.Message}");
            }
        }

        SetAvatar(avatarKey);
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
            avatarImage.sprite = sprite;
    }

    public void OnClickOpenChat()
    {
        // ۱. پاک کردن تمام پیام‌های این شخص از سرور تا دفعه بعد دوباره پریفبش ساخته نشه
        if (uiManager != null)
        {
            uiManager.RemoveAllMessagesFromUser(currentMessage.fromId);
        }

        // ۲. بستن پنل اینباکس
        if (uiManager != null && uiManager.inboxPanel != null)
        {
            uiManager.inboxPanel.GetComponent<AutoPanelAnimator>().ClosePanel();
        }

        // ۳. باز کردن چت خصوصی با شخص
        Sprite currentAvatar = avatarImage != null ? avatarImage.sprite : null;
        ChatRoomUI.Instance.OpenPrivateChat(currentMessage.fromId, currentMessage.subject, currentAvatar);

        // ۴. نابود کردن کامل این پریفب از روی صفحه
        Destroy(gameObject);
    }
}