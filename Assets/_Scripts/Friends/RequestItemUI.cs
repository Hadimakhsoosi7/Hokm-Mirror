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
            if (acceptButton != null) acceptButton.onClick.AddListener(OnAcceptClicked);
            if (rejectButton != null) rejectButton.onClick.AddListener(OnRejectClicked);
        }

        public void Setup(TetraServer.Friends.SearchResult.Row row, Action onHandledCallback)
        {
            requestRow = row;
            onHandled = onHandledCallback;

            // بررسی امن برای جلوگیری از کرش در صورت فراموش کردن متصل کردن در Inspector
            if (nameText != null)
            {
                nameText.text = row.Info.Nickname;
            }
            else
            {
                Debug.LogError("🛑 [UI Error] 'nameText' is NOT assigned in the Inspector!");
            }

            // لود آواتار با سیستم چندحالته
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

            // ۱. تلاش اول: فرمت جدید (دارای کلید Selected)
            string keyFromSelected = avatarData["Selected"].asString;
            if (!string.IsNullOrEmpty(keyFromSelected))
            {
                SetAvatar(keyFromSelected);
                return;
            }

            // ۲. تلاش دوم: فرمت متنی ساده
            string asStringData = avatarData.asString;
            if (!string.IsNullOrEmpty(asStringData) && !asStringData.StartsWith("{"))
            {
                SetAvatar(asStringData);
                return;
            }

            // ۳. تلاش سوم: فرمت قدیمی JSON (دارای متغیر Boolean)
            try
            {
                var jObj = avatarData.ToJObject();
                if (jObj != null)
                {
                    foreach (var prop in jObj.Properties())
                    {
                        if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
                        {
                            SetAvatar(prop.Name);
                            return;
                        }
                    }
                }
            }
            catch { }
        }

        private void SetAvatar(string avatarKey)
        {
            if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null)
                avatarImage.sprite = sprite;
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