using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Hokm.UI
{
    public class FriendsButtonUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Button friendsButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject friendsPanel;

        [Header("Badge")]
        [SerializeField] private GameObject badgeObject;
        [SerializeField] private TextMeshProUGUI badgeText;

        private void Awake()
        {
            friendsButton.onClick.AddListener(OnFriendsButtonClicked);

            // به جای SetActive(false)، متد جدیدی که نوشتیم رو صدا می‌زنیم
            closeButton.onClick.AddListener(CloseFriendsPanel);
        }

        private void OnEnable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest += OnNewFriendRequest;
            UpdateBadge();
        }

        private void OnDisable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest -= OnNewFriendRequest;
        }

        private void OnFriendsButtonClicked()
        {
            // اگر پنل خاموشه، روشنش کن (اسکریپت AutoPanelAnimator خودش انیمیشن باز شدن رو اجرا می‌کنه)
            if (!friendsPanel.activeSelf)
            {
                friendsPanel.SetActive(true);
            }
            else // اگر پنل روشنه، با انیمیشن ببندش
            {
                CloseFriendsPanel();
            }
        }

        // این متد رو اضافه کردیم تا انیمیشن رو تشخیص بده
        private void CloseFriendsPanel()
        {
            AutoPanelAnimator animator = friendsPanel.GetComponent<AutoPanelAnimator>();

            if (animator != null)
            {
                // اگر پنل اسکریپت انیمیشن رو داشت، با انیمیشن ببند
                animator.ClosePanel();
            }
            else
            {
                // اگر نداشت (یا یادت رفته بود اسکریپت رو به پنل بدی)، همون درجا خاموشش کن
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