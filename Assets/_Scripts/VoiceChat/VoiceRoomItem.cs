using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro; // اضافه شده برای TextMeshPro

namespace Tetra.Voice.UI
{
    public class VoiceRoomItem : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI txtCreatorName;
        [SerializeField] private TextMeshProUGUI txtOnlineCount;
        [SerializeField] private Image imgAvatar;

        [Header("Buttons")]
        [SerializeField] private Button btnJoin;  // دکمه پیوستن
        [SerializeField] private Button btnLeave; // دکمه خروج (باید به پریفب اضافه کنی)

        private string _roomId;

        /// <summary>
        /// مقداردهی اولیه ردیف و بررسی وضعیت دکمه‌ها
        /// </summary>
        public void Setup(string roomId, string creatorName, int currentPlayers, int maxPlayers,
                          bool isConnectedToAnyRoom, bool isConnectedToThisRoom,
                          Action<string> onJoinClicked, Action<string> onLeaveClicked)
        {
            _roomId = roomId;
            txtCreatorName.text = creatorName;

            // فرمت ساده عدد بدون هیچ‌گونه تبدیل
            txtOnlineCount.text = $"{currentPlayers}/{maxPlayers}";

            // پاکسازی رویدادهای قبلی
            btnJoin.onClick.RemoveAllListeners();
            btnLeave.onClick.RemoveAllListeners();

            // ================= منطق نمایش دکمه‌ها =================
            if (isConnectedToThisRoom)
            {
                // ۱. اگر کاربر الان داخل همین روم است: 
                // دکمه پیوستن مخفی و دکمه خروج نمایش داده می‌شود
                btnJoin.gameObject.SetActive(false);
                btnLeave.gameObject.SetActive(true);
            }
            else
            {
                // ۲. اگر کاربر داخل این روم نیست:
                btnLeave.gameObject.SetActive(false);
                btnJoin.gameObject.SetActive(true);

                // اگر کاربر در یک روم "دیگر" است، دکمه پیوستن این روم باید غیرفعال (خاکستری) شود
                // تا زمانی که از روم قبلی خارج نشده نتواند وارد روم جدید شود
                btnJoin.interactable = !isConnectedToAnyRoom;
            }

            // اتصال کلیک‌ها
            btnJoin.onClick.AddListener(() => onJoinClicked?.Invoke(_roomId));
            btnLeave.onClick.AddListener(() => onLeaveClicked?.Invoke(_roomId));
        }

        public void SetAvatar(Sprite avatarSprite)
        {
            if (imgAvatar != null && avatarSprite != null)
            {
                imgAvatar.sprite = avatarSprite;
            }
        }
    }
}