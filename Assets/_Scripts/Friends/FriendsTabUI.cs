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

        private List<GameObject> friendItems = new List<GameObject>();

        private void OnEnable()
        {
            RefreshFriendsList();
            TetraServer.Friends.OnAddFriend += OnFriendAdded;
            TetraServer.Friends.OnRemoveFriend += OnFriendRemoved;
            TetraServer.Friends.OnUpdateFriend += OnFriendUpdated;
        }

        private void OnDisable()
        {
            TetraServer.Friends.OnAddFriend -= OnFriendAdded;
            TetraServer.Friends.OnRemoveFriend -= OnFriendRemoved;
            TetraServer.Friends.OnUpdateFriend -= OnFriendUpdated;
        }

        private void RefreshFriendsList()
        {
            ClearList();

            var friends = TetraServer.Friends.Members;

            if (friends.Count == 0)
            {
                emptyMessageText.gameObject.SetActive(true);
                emptyMessageText.text = "هنوز دوستی ندارید";
            }
            else
            {
                emptyMessageText.gameObject.SetActive(false);

                foreach (var friend in friends)
                {
                    CreateFriendItem(friend);
                }
            }
        }

        private void CreateFriendItem(TetraServer.Friends.Friend friend)
        {
            GameObject item = Instantiate(friendItemPrefab, friendsContainer);
            FriendItemUI itemUI = item.GetComponent<FriendItemUI>();
            itemUI.Setup(friend);
            friendItems.Add(item);
        }

        private void ClearList()
        {
            foreach (var item in friendItems)
            {
                Destroy(item);
            }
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

        private void OnFriendUpdated(TetraServer.Friends.Friend friend)
        {
            RefreshFriendsList();
        }
    }
}
