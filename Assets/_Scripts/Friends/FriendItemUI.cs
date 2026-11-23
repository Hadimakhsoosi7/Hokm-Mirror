using UnityEngine;
using UnityEngine.UI;
using System;
using Tetra;
using Tetra.Data;
using RTLTMPro;

namespace Hokm.UI
{
    public class FriendItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private RTLTextMeshPro levelText;
        [SerializeField] private GameObject onlineIndicator;
        [SerializeField] private Button removeButton;
        [SerializeField] private Button chatButton;

        // 🟢 دکمه جدید برای دعوت مستقیم به بازی دوستانه
        [SerializeField] private Button inviteButton;

        [SerializeField] private Button openProfileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

        [Header("Notification")]
        [SerializeField] private GameObject unreadDotIndicator;

        private TetraServer.Friends.Friend friend;

        public string AccountId => friend?.Info.AccountId;

        private void Awake()
        {
            if (removeButton != null)
                removeButton.onClick.AddListener(OnRemoveClicked);

            if (chatButton != null)
                chatButton.onClick.AddListener(OnChatClicked);

            if (openProfileButton != null)
                openProfileButton.onClick.AddListener(OnProfileClicked);

            if (inviteButton != null)
                inviteButton.onClick.AddListener(OnInviteClicked);
        }

        private void Start()
        {
            if (ChatRoomManager.Instance != null)
            {
                ChatRoomManager.Instance.OnUnreadPrivateMessage += HandleUnreadMessage;
            }
        }

        private void OnEnable()
        {
            if (inviteButton != null)
            {
                inviteButton.gameObject.SetActive(FriendsButtonUI.IsInviteModeActive);
            }
        }

        private void OnDestroy()
        {
            if (ChatRoomManager.Instance != null)
            {
                ChatRoomManager.Instance.OnUnreadPrivateMessage -= HandleUnreadMessage;
            }
        }

        private void HandleUnreadMessage(string senderAccountId)
        {
            if (friend != null && friend.Info.AccountId == senderAccountId)
            {
                if (unreadDotIndicator != null)
                    unreadDotIndicator.SetActive(true);
            }
        }

        private void OnProfileClicked()
        {
            if (friend == null || string.IsNullOrEmpty(friend.Info.AccountId)) return;

            if (ProfilePanelUI.Instance != null)
            {
                ProfilePanelUI.Instance.OpenProfileFromNetwork(friend.Info.AccountId);
            }
        }

        // 🟢 متد جدید که وقتی کاربر روی دکمه دعوت دوست کلیک می‌کند اجرا می‌شود
        private void OnInviteClicked()
        {
            if (friend == null) return;

            // ۱. گرفتن کد میز فعلی از منیجر بازی دوستانه
            string roomCode = "";
            if (FriendlyMatchUIManager.Instance != null && FriendlyMatchUIManager.Instance.roomCodeDisplay != null)
            {
                roomCode = FriendlyMatchUIManager.Instance.roomCodeDisplay.text;
            }

            // ۲. بررسی اینکه آیا واقعا میزی ساخته شده یا خیر
            if (string.IsNullOrEmpty(roomCode))
            {
                GameLog.LogWarning("برای دعوت کردن این شخص، ابتدا باید یک میز دوستانه بسازید!");
                // اگر سیستم Toast پیام دارید می‌توانید اینجا به کاربر خطا نشان دهید
                return;
            }

            // ۳. خاموش کردن نقطه قرمز نوتیفیکیشن
            if (unreadDotIndicator != null)
                unreadDotIndicator.SetActive(false);

            if (ChatRoomManager.Instance != null)
                ChatRoomManager.Instance.MarkAsRead(friend.Info.AccountId);

            Sprite avatarSprite = avatarImage != null ? avatarImage.sprite : null;

            // ۴. فراخوانی متد جدید برای باز کردن PV به همراه دعوت‌نامه!
            if (ChatRoomUI.Instance != null)
            {
                ChatRoomUI.Instance.OpenPrivateChatWithInvite(
                    friend.Info.AccountId,
                    friend.Info.Nickname,
                    avatarSprite,
                    roomCode
                );
            }
        }

        private void OnChatClicked()
        {
            if (friend == null) return;

            Sprite avatarSprite = null;
            if (avatarImage != null)
                avatarSprite = avatarImage.sprite;

            if (unreadDotIndicator != null)
                unreadDotIndicator.SetActive(false);

            if (ChatRoomManager.Instance != null)
                ChatRoomManager.Instance.MarkAsRead(friend.Info.AccountId);

            ChatRoomUI.Instance.OpenPrivateChat(
                friend.Info.AccountId,
                friend.Info.Nickname,
                avatarSprite
            );
        }

        public void Setup(TetraServer.Friends.Friend friendData)
        {
            friend = friendData;

            if (nameText != null)
                nameText.text = friend.Info.Nickname;

            if (onlineIndicator != null)
                onlineIndicator.SetActive(friend.Info.IsOnline);

            SetAvatarFromAccountInfo(friend.Info);
            SetLevelFromAccountInfo(friend.Info);

            if (unreadDotIndicator != null && ChatRoomManager.Instance != null)
            {
                bool hasUnread = ChatRoomManager.Instance.UnreadSenders.Contains(friend.Info.AccountId);
                unreadDotIndicator.SetActive(hasUnread);
            }

            if (inviteButton != null)
            {
                inviteButton.gameObject.SetActive(FriendsButtonUI.IsInviteModeActive);
            }
        }

        private void SetLevelFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (levelText == null || info?.Avatar == null) return;

            int level = 1;

            try
            {
                int xp = info.Avatar["Stats"][ProgressManager.XpField].asIntDef(0);
                level = ProgressManager.GetLevelFromTotalXP(xp);
            }
            catch (Exception e)
            {
                GameLog.LogWarning($"[FriendItemUI] Could not read XP for level: {e.Message}");
            }

            levelText.text = level.ToString();
        }

        public void UpdateOnlineStatus(bool isOnline)
        {
            if (onlineIndicator != null)
                onlineIndicator.SetActive(isOnline);
        }

        private void SetAvatarFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (info?.Avatar == null) return;
            SetAvatarFromFlexData(info.Avatar);
        }

        private void SetAvatarFromFlexData(FlexData avatarData)
        {
            if (avatarData == null) return;

            string avatarKey = avatarData["Appearance"]["Selected"].asString;

            if (!string.IsNullOrEmpty(avatarKey))
            {
                SetAvatar(avatarKey);
            }
        }

        private void SetAvatar(string avatarKey)
        {
            if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null)
                avatarImage.sprite = sprite;
        }

        private void OnRemoveClicked()
        {
            if (removeButton == null) return;
            removeButton.interactable = false;

            TetraServer.Friends.RemoveFriend(friend.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    Destroy(gameObject);
                }
                else
                {
                    removeButton.interactable = true;
                }
            });
        }
    }
}