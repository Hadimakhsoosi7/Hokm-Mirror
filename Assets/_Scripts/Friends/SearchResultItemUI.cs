using UnityEngine;
using UnityEngine.UI;
using Tetra;
using RTLTMPro;

namespace Hokm.UI
{
    public class SearchResultItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private RTLTextMeshPro statusText;
        [SerializeField] private Button addButton;
        [SerializeField] private ProfileButton profileButton;

        private TetraServer.Friends.SearchResult.Row resultRow;

        private void Awake()
        {
            addButton.onClick.AddListener(OnAddClicked);
        }

        public void Setup(TetraServer.Friends.SearchResult.Row row)
        {
            resultRow = row;

            nameText.text = row.Info.Nickname;
            statusText.text = row.Info.IsOnline ? "آنلاین" : "آفلاین";
            statusText.color = row.Info.IsOnline ? Color.green : Color.gray;

            // Wire up ProfileButton
            if (profileButton != null)
            {
                profileButton.SetSearchResult(row);
                Debug.Log($"[SearchResultItemUI] ✅ SetSearchResult called for '{row.Info.Nickname}'");
            }
            else
            {
                Debug.LogError("[SearchResultItemUI] ❌ profileButton is NULL! Drag it in the prefab Inspector.");
            }

            switch (row.State)
            {
                case TetraServer.FriendState.Accepted:
                    addButton.GetComponentInChildren<Text>().text = "دوست است";
                    addButton.interactable = false;
                    break;
                case TetraServer.FriendState.RequestPending:
                    addButton.GetComponentInChildren<Text>().text = "درخواست ارسال شده";
                    addButton.interactable = false;
                    break;
                case TetraServer.FriendState.Requested:
                    addButton.GetComponentInChildren<Text>().text = "پذیرش درخواست";
                    addButton.interactable = true;
                    break;
                default:
                    addButton.GetComponentInChildren<Text>().text = "افزودن";
                    addButton.interactable = true;
                    break;
            }
        }

        private void OnAddClicked()
        {
            addButton.interactable = false;

            if (resultRow.State == TetraServer.FriendState.Requested)
            {
                TetraServer.Friends.AcceptFriendRequest(resultRow.Info.AccountId, (result) =>
                {
                    if (result.status == TetraServer.Friends.Result.Status.Successful)
                    {
                        addButton.GetComponentInChildren<Text>().text = "دوست است";
                        Debug.Log("درخواست دوستی پذیرفته شد");
                    }
                    else
                    {
                        Debug.LogError($"خطا: {result.ErrorCode}");
                        addButton.interactable = true;
                    }
                });
            }
            else
            {
                TetraServer.Friends.SendFriendRequest(resultRow.Info.AccountId, (result) =>
                {
                    if (result.status == TetraServer.Friends.Result.Status.Successful)
                    {
                        addButton.GetComponentInChildren<Text>().text = "درخواست ارسال شده";
                        Debug.Log("درخواست دوستی ارسال شد");
                    }
                    else
                    {
                        Debug.LogError($"خطا: {result.ErrorCode}");
                        addButton.interactable = true;
                    }
                });
            }
        }
    }
}
