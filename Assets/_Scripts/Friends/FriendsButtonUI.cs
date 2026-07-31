using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Hokm.UI
{
    public class FriendsButtonUI : MonoBehaviour
    {
        // 🟢 ساخت یک رویداد سراسری برای آپدیت دستی بج‌ها
        public static System.Action OnForceUpdateBadges;

        [Header("References")]
        [SerializeField] private Button firstFriendsButton;  // 🟢 دکمه اول برای باز کردن پنل
        [SerializeField] private Button secondFriendsButton; // 🟢 دکمه دوم برای باز کردن پنل
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject friendsPanel;

        [Header("Badge")]
        [SerializeField] private GameObject badgeObject;
        [SerializeField] private TextMeshProUGUI badgeText;

        private void Awake()
        {
            // 🟢 متصل کردن هر دو دکمه به یک متد واحد
            if (firstFriendsButton != null)
                firstFriendsButton.onClick.AddListener(OnFriendsButtonClicked);

            if (secondFriendsButton != null)
                secondFriendsButton.onClick.AddListener(OnFriendsButtonClicked);

            if (closeButton != null)
                closeButton.onClick.AddListener(CloseFriendsPanel);
        }

        private void OnEnable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest += OnNewFriendRequest;
            // 🟢 گوش دادن به رویداد آپدیت دستی
            OnForceUpdateBadges += UpdateBadge;

            UpdateBadge();
        }

        private void OnDisable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest -= OnNewFriendRequest;
            // 🟢 قطع گوش دادن
            OnForceUpdateBadges -= UpdateBadge;
        }

        private void OnFriendsButtonClicked()
        {
            // این متد حالا توسط هر دو دکمه صدا زده می‌شود
            if (!friendsPanel.activeSelf)
            {
                friendsPanel.SetActive(true);
            }
            else
            {
                CloseFriendsPanel();
            }
        }

        private void CloseFriendsPanel()
        {
            AutoPanelAnimator animator = friendsPanel.GetComponent<AutoPanelAnimator>();

            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                friendsPanel.SetActive(false);
            }
        }

        private void OnNewFriendRequest(Tetra.TetraServer.Friends.Friend _)
        {
            UpdateBadge();
        }

        private void UpdateBadge()
        {
            int count = Tetra.TetraServer.Friends.InBoxFriendRequestCount;

            if (badgeObject != null)
            {
                badgeObject.SetActive(count > 0);
                if (badgeText != null)
                    badgeText.text = count > 99 ? "99+" : count.ToString();
            }
        }
    }
}