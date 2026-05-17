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
        [SerializeField] private RTLTextMeshPro levelText; // اضافه شدن فیلد لول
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

            // بررسی امن برای نام
            if (nameText != null)
            {
                nameText.text = row.Info.Nickname;
            }
            else
            {
                Debug.LogError("🛑 [UI Error] 'nameText' is NOT assigned in the Inspector!");
            }

            // لود آواتار با سیستم جدید
            SetAvatarFromAccountInfo(row.Info);

            // محاسبه و نمایش لول
            SetLevelFromAccountInfo(row.Info);

            // ProfileButton
            if (profileButton != null)
                profileButton.SetSearchResult(row);
        }

        // ======================== Avatar & Level ========================

        private void SetAvatarFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (info?.Avatar == null) return;
            SetAvatarFromFlexData(info.Avatar);
        }

        private void SetAvatarFromFlexData(FlexData avatarData)
        {
            if (avatarData == null) return;

            // خواندن کلید آواتار با فرمت جدید و استانداردی که ساختیم
            string avatarKey = avatarData["Appearance"]["Selected"].asString;

            // سیستم جایگزین (Fallback) برای کسانی که دیتای قدیمی دارند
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
                // خواندن XP از گروه Stats 
                int xp = info.Avatar["Stats"]["XP"].asIntDef(0);

                level = ProgressManager.GetLevelFromTotalXP(xp);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RequestItemUI] Could not read XP for level: {e.Message}");
            }

            levelText.text = level.ToString();
        }

        // ======================== Accept / Reject ========================

        private void OnAcceptClicked()
        {
            if (acceptButton != null) acceptButton.interactable = false;
            if (rejectButton != null) rejectButton.interactable = false;

            TetraServer.Friends.AcceptFriendRequest(requestRow.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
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