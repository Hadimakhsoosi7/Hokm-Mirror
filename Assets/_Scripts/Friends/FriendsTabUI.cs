using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Tetra;
using RTLTMPro;

namespace Hokm.UI
{
    public class FriendsTabUI : MonoBehaviour
    {
        [SerializeField] private Transform friendsContainer;
        [SerializeField] private GameObject friendItemPrefab;
        [SerializeField] private RTLTextMeshPro emptyMessageText;

        private List<FriendItemUI> friendItems = new List<FriendItemUI>();

        private void OnEnable()
        {
            RefreshFriendsList();
            TetraServer.Friends.OnAddFriend    += OnFriendAdded;
            TetraServer.Friends.OnRemoveFriend += OnFriendRemoved;
            TetraServer.Friends.OnUpdateFriend += OnFriendUpdated;
        }

        private void OnDisable()
        {
            TetraServer.Friends.OnAddFriend    -= OnFriendAdded;
            TetraServer.Friends.OnRemoveFriend -= OnFriendRemoved;
            TetraServer.Friends.OnUpdateFriend -= OnFriendUpdated;
        }

        private void RefreshFriendsList()
        {
            ClearList();

            var friends = TetraServer.Friends.Members;
            PlayerEngagementAnalytics.Social("has_friends", friends.Count > 0);

            if (friends.Count == 0)
            {
                emptyMessageText.gameObject.SetActive(true);
                emptyMessageText.text = "هنوز دوستی ندارید";
                return;
            }

            emptyMessageText.gameObject.SetActive(false);

            foreach (var friend in friends)
                CreateFriendItem(friend);
        }

        private void CreateFriendItem(TetraServer.Friends.Friend friend)
        {
            GameObject item = Instantiate(friendItemPrefab, friendsContainer);
            FriendItemUI itemUI = item.GetComponent<FriendItemUI>();
            itemUI.Setup(friend);
            friendItems.Add(itemUI);  // ✅ حالا FriendItemUI ذخیره میشه
        }

        private void ClearList()
        {
            foreach (var item in friendItems)
                Destroy(item.gameObject);
            friendItems.Clear();
        }

        private void OnFriendAdded(TetraServer.Friends.Friend friend)
        {
            RefreshFriendsList();
        }

        private void OnFriendRemoved(TetraServer.Friends.Friend friend)
        {
            RefreshFriendsList();
        }

        // ✅ فقط آیتم مربوطه آپدیت میشه، نه کل لیست
        private void OnFriendUpdated(TetraServer.Friends.Friend friend)
        {
            var item = friendItems.Find(i => i.AccountId == friend.Info.AccountId);
            if (item != null)
                item.UpdateOnlineStatus(friend.Info.IsOnline);
        }
    }
}
