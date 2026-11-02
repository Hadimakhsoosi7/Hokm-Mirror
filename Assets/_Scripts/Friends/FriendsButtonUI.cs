using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Hokm.UI
{
    public class FriendsButtonUI : MonoBehaviour
    {
        // رویداد سراسری برای آپدیت دستی بج‌ها
        public static System.Action OnForceUpdateBadges;

        // 🟢 متغیر جدید برای تشخیص اینکه آیا در حالت دعوت هستیم یا نه
        public static bool IsInviteModeActive = false;

        [Header("References")]
        [SerializeField] private Button firstFriendsButton;  // دکمه منوی اصلی (بدون دعوت)
        [SerializeField] private Button secondFriendsButton; // دکمه داخل میز (با دعوت)
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject friendsPanel;
        [SerializeField] private SocialFooterUI socialFooter;

        [Header("Badge")]
        [SerializeField] private GameObject badgeObject;
        [SerializeField] private TextMeshProUGUI badgeText;

        private void Awake()
        {
            // 🟢 دکمه اول: false می‌فرستد (دعوت خاموش)
            if (firstFriendsButton != null)
                firstFriendsButton.onClick.AddListener(() => OnFriendsButtonClicked(false));

            // 🟢 دکمه دوم: true می‌فرستد (دعوت روشن)
            if (secondFriendsButton != null)
                secondFriendsButton.onClick.AddListener(() => OnFriendsButtonClicked(true));

            if (closeButton != null)
                closeButton.onClick.AddListener(CloseFriendsPanel);
        }

        private void OnEnable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest += OnNewFriendRequest;
            OnForceUpdateBadges += UpdateBadge;
            UpdateBadge();
        }

        private void OnDisable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest -= OnNewFriendRequest;
            OnForceUpdateBadges -= UpdateBadge;
        }

        private void OnFriendsButtonClicked(bool isInviteMode)
        {
            if (!isInviteMode && socialFooter != null)
            {
                if (ChatRoomUI.Instance != null) ChatRoomUI.Instance.ClearInviteText();
                socialFooter.OpenFriends();
                return;
            }
            IsInviteModeActive = isInviteMode;

            if (!isInviteMode)
            {
                if (ChatRoomUI.Instance != null)
                {
                    ChatRoomUI.Instance.ClearInviteText();
                }
            }

            if (isInviteMode || !friendsPanel.activeSelf)
            {
                AutoPanelAnimator.OpenPopup(friendsPanel);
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
