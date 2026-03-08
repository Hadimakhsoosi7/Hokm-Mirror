using UnityEngine;
using UnityEngine.UI;
using System;
using Tetra;
using RTLTMPro;

namespace Hokm.UI
{
    public class RequestItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button rejectButton;

        private TetraServer.Friends.SearchResult.Row requestRow;
        private Action onHandled;

        private void Awake()
        {
            acceptButton.onClick.AddListener(OnAcceptClicked);
            rejectButton.onClick.AddListener(OnRejectClicked);
        }

        public void Setup(TetraServer.Friends.SearchResult.Row row, Action onHandledCallback)
        {
            requestRow = row;
            onHandled = onHandledCallback;

            nameText.text = row.Info.Nickname;

            // TODO: Load avatar
        }

        private void OnAcceptClicked()
        {
            acceptButton.interactable = false;
            rejectButton.interactable = false;

            TetraServer.Friends.AcceptFriendRequest(requestRow.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    Debug.Log("درخواست دوستی پذیرفته شد");
                    onHandled?.Invoke();
                }
                else
                {
                    Debug.LogError($"خطا در پذیرش درخواست: {result.ErrorCode}");
                    acceptButton.interactable = true;
                    rejectButton.interactable = true;
                }
            });
        }

        private void OnRejectClicked()
        {
            acceptButton.interactable = false;
            rejectButton.interactable = false;

            TetraServer.Friends.RejectFriendRequest(requestRow.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    Debug.Log("درخواست دوستی رد شد");
                    onHandled?.Invoke();
                }
                else
                {
                    Debug.LogError($"خطا در رد درخواست: {result.ErrorCode}");
                    acceptButton.interactable = true;
                    rejectButton.interactable = true;
                }
            });
        }
    }
}
