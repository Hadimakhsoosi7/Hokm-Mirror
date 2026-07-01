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

        // 🟢 این دکمه جایگزین ProfileButton شد. این کامپوننت رو به دکمه‌ای که می‌خوای باهاش پروفایل باز بشه متصل کن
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

            // 🟢 اضافه کردن لیسنر برای باز کردن پروفایل
            if (openProfileButton != null)
                openProfileButton.onClick.AddListener(OnProfileClicked);
        }

        private void Start()
        {
            if (ChatRoomManager.Instance != null)
            {
                ChatRoomManager.Instance.OnUnreadPrivateMessage += HandleUnreadMessage;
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

        // 🟢 متد جدید برای باز کردن پروفایل
        private void OnProfileClicked()
        {
            if (friend == null || string.IsNullOrEmpty(friend.Info.AccountId)) return;

            if (ProfilePanelUI.Instance != null)
            {
                // فراخوانی مستقیم سیستم شبکه‌ای جدید برای دریافت و نمایش پروفایل کامل
                ProfilePanelUI.Instance.OpenProfileFromNetwork(friend.Info.AccountId);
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
        }

        private void SetLevelFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (levelText == null || info?.Avatar == null) return;

            int level = 1;

            try
            {
                int xp = info.Avatar["Stats"]["XP"].asIntDef(0);
                level = ProgressManager.GetLevelFromTotalXP(xp);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FriendItemUI] Could not read XP for level: {e.Message}");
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