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
        [SerializeField] private GameObject onlineIndicator;
        [SerializeField] private Button removeButton;
        [SerializeField] private Button chatButton; // دکمه چت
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

            // 1. آماده‌سازی UI اصلی (بدون آرگومان)
            if (ChatRoomUI.Instance != null)
            {
                ChatRoomUI.Instance.OpenChat();
                // تنظیم نام دوست در بالای پنل چت خصوصی
                ChatRoomUI.Instance.SetHeaderTitle(friend.Info.Nickname);
            }

            // 2. درخواست اتصال به روم خصوصی سرور (Async)
            // پنل به صورت خودکار توسط رویداد OnRoomJoined باز خواهد شد
            ChatRoomManager.Instance.JoinPrivateChat(friend.Info.AccountId);
        }

        public void Setup(TetraServer.Friends.Friend friendData)
        {
            friend = friendData;
            nameText.text = friend.Info.Nickname;
            onlineIndicator.SetActive(friend.Info.IsOnline);
            SetAvatarFromAccountInfo(friend.Info);

            if (profileButton != null)
                profileButton.SetFriend(friend);
        }

        public void UpdateOnlineStatus(bool isOnline)
        {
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
            try
            {
                var jObj = avatarData.ToJObject();
                if (jObj == null) return;
                foreach (var prop in jObj.Properties())
                {
                    if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
                    {
                        SetAvatar(prop.Name);
                        return;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
        }

        private void SetAvatar(string avatarKey)
        {
            if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;
            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null) avatarImage.sprite = sprite;
        }

        private void OnRemoveClicked()
        {
            removeButton.interactable = false;
            TetraServer.Friends.RemoveFriend(friend.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                    Destroy(gameObject);
                else
                    removeButton.interactable = true;
            });
        }
    }
}
