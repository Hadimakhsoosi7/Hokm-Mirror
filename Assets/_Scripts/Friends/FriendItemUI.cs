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

            // بررسی امن برای تکست
            if (nameText != null)
                nameText.text = friend.Info.Nickname;

            if (onlineIndicator != null)
                onlineIndicator.SetActive(friend.Info.IsOnline);

            // لود آواتار با سیستم چندحالته
            SetAvatarFromAccountInfo(friend.Info);

            if (profileButton != null)
                profileButton.SetFriend(friend);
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

            // ۱. تلاش اول: فرمت جدید سرور (دارای کلید Selected)
            string keyFromSelected = avatarData["Selected"].asString;
            if (!string.IsNullOrEmpty(keyFromSelected))
            {
                SetAvatar(keyFromSelected);
                return;
            }

            // ۲. تلاش دوم: فرمت متنی ساده
            string asStringData = avatarData.asString;
            if (!string.IsNullOrEmpty(asStringData) && !asStringData.StartsWith("{"))
            {
                SetAvatar(asStringData);
                return;
            }

            // ۳. تلاش سوم: فرمت قدیمی JSON در سرور (متغیر Boolean)
            try
            {
                var jObj = avatarData.ToJObject();
                if (jObj != null)
                {
                    foreach (var prop in jObj.Properties())
                    {
                        if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
                        {
                            SetAvatar(prop.Name);
                            return;
                        }
                    }
                }
            }
            catch { }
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