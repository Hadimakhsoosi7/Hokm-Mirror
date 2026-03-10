using UnityEngine;
using UnityEngine.UI;
using System;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using RTLTMPro;

namespace Hokm.UI
{
    public class RequestItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button rejectButton;
        [SerializeField] private ProfileButton profileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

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

            // لود آواتار
            SetAvatarFromAccountInfo(row.Info);

            // ProfileButton
            if (profileButton != null)
                profileButton.SetSearchResult(row);
        }

        // ======================== Avatar ========================

        private void SetAvatarFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (info?.Avatar == null) return;
            SetAvatarFromFlexData(info.Avatar);
        }

        private void SetAvatarFromFlexData(FlexData avatarData)
        {
            if (avatarData == null) return;

            try
            {
                var jObj = avatarData.ToJObject();
                if (jObj == null) return;

                foreach (var prop in jObj.Properties())
                {
                    if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
                    {
                        SetAvatar(prop.Name);
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RequestItemUI] Avatar parse error: {e.Message}");
            }
        }

        private void SetAvatar(string avatarKey)
        {
            if (avatarImage == null || avatarDatabase == null) return;
            if (string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null)
                avatarImage.sprite = sprite;
        }

        // ======================== Accept / Reject ========================

        private void OnAcceptClicked()
        {
            acceptButton.interactable = false;
            rejectButton.interactable = false;

            TetraServer.Friends.AcceptFriendRequest(requestRow.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    onHandled?.Invoke();
                }
                else
                {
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
                    onHandled?.Invoke();
                }
                else
                {
                    acceptButton.interactable = true;
                    rejectButton.interactable = true;
                }
            });
        }
    }
}
