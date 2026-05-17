using UnityEngine;
using UnityEngine.UI;
using System;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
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
        [SerializeField] private ProfileButton profileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

        private TetraServer.Friends.Friend friend;

        public string AccountId => friend?.Info.AccountId;

        private void Awake()
        {
            if (removeButton != null)
                removeButton.onClick.AddListener(OnRemoveClicked);

            if (chatButton != null)
                chatButton.onClick.AddListener(OnChatClicked);
        }

        private void OnChatClicked()
        {
            if (friend == null) return;

            Sprite avatarSprite = null;
            if (avatarImage != null)
                avatarSprite = avatarImage.sprite;

            ChatRoomUI.Instance.OpenPrivateChat(
                friend.Info.AccountId,
                friend.Info.Nickname,
                avatarSprite
            );
        }

        public void Setup(TetraServer.Friends.Friend friendData)
        {
            friend = friendData;

            // بررسی امن برای تکست نام
            if (nameText != null)
                nameText.text = friend.Info.Nickname;

            if (onlineIndicator != null)
                onlineIndicator.SetActive(friend.Info.IsOnline);

            // لود آواتار
            SetAvatarFromAccountInfo(friend.Info);

            // خواندن و نمایش سطح (Level)
            SetLevelFromAccountInfo(friend.Info); // <--- این خط اضافه شد

            if (profileButton != null)
                profileButton.SetFriend(friend);
        }

        private void SetLevelFromAccountInfo(TetraServer.AccountInfo info)
        {
            // اگر تکست لول ست نشده بود، نیازی به پردازش نیست
            if (levelText == null || info?.Avatar == null) return;

            int level = 1;

            try
            {
                // خواندن XP از گروه Stats که خودمان ساخته بودیم
                int xp = info.Avatar["Stats"]["XP"].asIntDef(0);

                // تبدیل XP به سطح با متد ProgressManager
                level = ProgressManager.GetLevelFromTotalXP(xp);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FriendItemUI] Could not read XP for level: {e.Message}");
            }

            // نمایش سطح در رابط کاربری
            levelText.text = level.ToString();
        }

        public void UpdateOnlineStatus(bool isOnline)
        {
            if (onlineIndicator != null)
                onlineIndicator.SetActive(isOnline);
        }

        // ======================== Avatar ========================

        private void SetAvatarFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (info?.Avatar == null) return;
            SetAvatarFromFlexData(info.Avatar);
        }

        private void SetAvatarFromFlexData(FlexData avatarData)
        {
            if (avatarData == null) return;

            // خواندن فرمت جدید و استانداردی که ساختیم (از گروه Appearance)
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

        // ======================== Remove Friend ========================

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