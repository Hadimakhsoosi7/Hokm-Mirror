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
            closeButton.onClick.AddListener(() => friendsPanel.SetActive(false));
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
            friendsPanel.SetActive(!friendsPanel.activeSelf);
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
