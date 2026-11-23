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
        [SerializeField] private RTLTextMeshPro levelText;
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button rejectButton;
        [SerializeField] private ProfileButton profileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

        private TetraServer.Friends.SearchResult.Row requestRow;
        private Action onHandled;

        private void Awake()
        {
            if (acceptButton != null) acceptButton.onClick.AddListener(OnAcceptClicked);
            if (rejectButton != null) rejectButton.onClick.AddListener(OnRejectClicked);
        }

        public void Setup(TetraServer.Friends.SearchResult.Row row, Action onHandledCallback)
        {
            requestRow = row;
            onHandled = onHandledCallback;

            if (nameText != null)
            {
                nameText.text = row.Info.Nickname;
            }
            else
            {
                Debug.LogError("🛑 [UI Error] 'nameText' is NOT assigned in the Inspector!");
            }

            SetAvatarFromAccountInfo(row.Info);
            SetLevelFromAccountInfo(row.Info);

            if (profileButton != null)
                profileButton.SetSearchResult(row);
        }

        private void SetAvatarFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (info?.Avatar == null) return;
            SetAvatarFromFlexData(info.Avatar);
        }

        private void SetAvatarFromFlexData(FlexData avatarData)
        {
            if (avatarData == null) return;

            string avatarKey = avatarData["Appearance"]["Selected"].asString;

            if (string.IsNullOrEmpty(avatarKey))
            {
                avatarKey = "Avatar01";
            }

            SetAvatar(avatarKey);
        }

        private void SetAvatar(string avatarKey)
        {
            if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null)
                avatarImage.sprite = sprite;
        }

        private void SetLevelFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (levelText == null || info?.Avatar == null) return;

            int level = 1;

            try
            {
                int xp = info.Avatar["Stats"][ProgressManager.XpField].asIntDef(0);
                level = ProgressManager.GetLevelFromTotalXP(xp);
            }
            catch (Exception e)
            {
                GameLog.LogWarning($"[RequestItemUI] Could not read XP for level: {e.Message}");
            }

            levelText.text = level.ToString();
        }

        private void OnAcceptClicked()
        {
            if (acceptButton != null) acceptButton.interactable = false;
            if (rejectButton != null) rejectButton.interactable = false;

            TetraServer.Friends.AcceptFriendRequest(requestRow.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    FriendsButtonUI.OnForceUpdateBadges?.Invoke();
                    onHandled?.Invoke();
                }
                else
                {
                    if (acceptButton != null) acceptButton.interactable = true;
                    if (rejectButton != null) rejectButton.interactable = true;
                }
            });
        }

        private void OnRejectClicked()
        {
            if (acceptButton != null) acceptButton.interactable = false;
            if (rejectButton != null) rejectButton.interactable = false;

            TetraServer.Friends.RejectFriendRequest(requestRow.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    FriendsButtonUI.OnForceUpdateBadges?.Invoke();
                    onHandled?.Invoke();
                }
                else
                {
                    if (acceptButton != null) acceptButton.interactable = true;
                    if (rejectButton != null) rejectButton.interactable = true;
                }
            });
        }
    }
}