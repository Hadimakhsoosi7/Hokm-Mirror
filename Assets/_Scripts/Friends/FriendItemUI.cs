using UnityEngine;
using UnityEngine.UI;
using Tetra;
using RTLTMPro;

namespace Hokm.UI
{
    public class FriendItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private GameObject onlineIndicator;
        [SerializeField] private Button removeButton;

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
        }

        public void UpdateOnlineStatus(bool isOnline)  
        {
            onlineIndicator.SetActive(isOnline);
        }

        private void OnRemoveClicked()
        {
            TetraServer.Friends.RemoveFriend(friend.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                    Debug.Log("Friend removed");
                else
                    Debug.LogError(result.ErrorCode);
            });
        }
    }
}
