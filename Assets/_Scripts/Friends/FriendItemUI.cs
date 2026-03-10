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
        [SerializeField] private ProfileButton profileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

        private TetraServer.Friends.Friend friend;

        public string AccountId => friend?.Info.AccountId;

        private void Awake()
        {
            removeButton.onClick.AddListener(OnRemoveClicked);
        }

        public void Setup(TetraServer.Friends.Friend friendData)
        {
            friend = friendData;

            nameText.text = friend.Info.Nickname;
            onlineIndicator.SetActive(friend.Info.IsOnline);

            // لود آواتار
            SetAvatarFromAccountInfo(friend.Info);

            // ProfileButton
            if (profileButton != null)
                profileButton.SetFriend(friend);
        }

        public void UpdateOnlineStatus(bool isOnline)
        {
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
            catch (Exception e)
            {
                Debug.LogWarning($"[FriendItemUI] Avatar parse error: {e.Message}");
            }
        }

        private void SetAvatar(string avatarKey)
        {
            if (avatarImage == null || avatarDatabase == null) return;
            if (string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null)
                avatarImage.sprite = sprite;
        }

        // ======================== Remove Friend ========================

        private void OnRemoveClicked()
        {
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
