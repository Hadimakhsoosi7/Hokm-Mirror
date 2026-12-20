using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Hokm.UI
{
    public class FriendsPanelUI : MonoBehaviour
    {
        [Header("Tabs")]
        [SerializeField] private Button friendsTabBtn;
        [SerializeField] private Button requestsTabBtn;
        [SerializeField] private Button searchTabBtn;

        [Header("Tab Panels")]
        [SerializeField] private GameObject friendsTab;
        [SerializeField] private GameObject requestsTab;
        [SerializeField] private GameObject searchTab;

        [Header("Badge")]
        [SerializeField] private GameObject requestsBadge;
        [SerializeField] private TextMeshProUGUI requestsBadgeText;

        [SerializeField] private Button closeBtn;

        private void Awake()
        {
            closeBtn.onClick.AddListener(Close);
            friendsTabBtn.onClick.AddListener(() => SwitchTab(0));
            requestsTabBtn.onClick.AddListener(() => SwitchTab(1));
            searchTabBtn.onClick.AddListener(() => SwitchTab(2));
        }

        private void OnEnable()
        {
            AnalyticsManager.Track("friends_open");
            Tetra.TetraServer.Friends.OnFriendRequest += OnFriendRequest;
            // 🟢 گوش دادن به رویداد سراسری
            FriendsButtonUI.OnForceUpdateBadges += UpdateBadge;

            SwitchTab(0);
            UpdateBadge();
        }

        private void OnDisable()
        {
            Tetra.TetraServer.Friends.OnFriendRequest -= OnFriendRequest;
            // 🟢 قطع گوش دادن
            FriendsButtonUI.OnForceUpdateBadges -= UpdateBadge;
        }

        public void Open() => gameObject.SetActive(true);
        public void Close() => gameObject.SetActive(false);

        private void OnFriendRequest(Tetra.TetraServer.Friends.Friend _) => UpdateBadge();

        private void SwitchTab(int index)
        {
            friendsTab.SetActive(index == 0);
            requestsTab.SetActive(index == 1);
            searchTab.SetActive(index == 2);

            friendsTabBtn.gameObject.SetActive(index != 0);
            requestsTabBtn.gameObject.SetActive(index != 1);
            searchTabBtn.gameObject.SetActive(index != 2);
        }

        private void UpdateBadge()
        {
            int count = Tetra.TetraServer.Friends.InBoxFriendRequestCount;
            requestsBadge.SetActive(count > 0);
            if (requestsBadgeText != null)
            {
                requestsBadgeText.text = count > 99 ? "99+" : count.ToString();
            }
        }
    }
}