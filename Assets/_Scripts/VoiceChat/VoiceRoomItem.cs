using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Tetra.Voice.UI
{
    public class VoiceRoomItem : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI txtCreatorName;
        [SerializeField] private TextMeshProUGUI txtOnlineCount;
        [SerializeField] private Image imgAvatar;

        [Header("Database")]
        [SerializeField] private AvatarDatabase avatarDatabase;

        [Header("Buttons")]
        [SerializeField] private Button btnJoin;
        // متغیر btnLeave کلاً حذف شد

        private string _roomId;

        // پارامتر onLeaveClicked از ورودی‌های متد حذف شد
        public void Setup(string roomId, string creatorName, int currentPlayers, int maxPlayers,
                          bool isConnectedToAnyRoom, bool isConnectedToThisRoom, string avatarKey,
                          Action<string> onJoinClicked)
        {
            _roomId = roomId;
            txtCreatorName.text = creatorName;
            txtOnlineCount.text = currentPlayers.ToString();

            btnJoin.onClick.RemoveAllListeners();

            // اگر داخل همین روم هستیم، فقط دکمه جوین مخفی میشه
            if (isConnectedToThisRoom)
            {
                btnJoin.gameObject.SetActive(false);
            }
            else
            {
                btnJoin.gameObject.SetActive(true);
                // اگر تو یه روم دیگه هستیم، نمیتونیم به این روم جوین بشیم
                btnJoin.interactable = !isConnectedToAnyRoom;
            }

            btnJoin.onClick.AddListener(() => onJoinClicked?.Invoke(_roomId));

            SetAvatar(avatarKey);
        }

        private void SetAvatar(string avatarKey)
        {
            if (imgAvatar == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

            var matchedAvatar = avatarDatabase.Avatars.FirstOrDefault(a => a.key == avatarKey);

            if (matchedAvatar.sprite != null)
            {
                imgAvatar.sprite = matchedAvatar.sprite;
            }
        }
    }
}