using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System;
using RTLTMPro;

namespace Hokm.UI
{
    public class SearchResultItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private RTLTextMeshPro statusText;
        [SerializeField] private RTLTextMeshPro uniqueIdText; // متغیر جدید برای نمایش Unique ID
        [SerializeField] private Button addButton;
        [SerializeField] private ProfileButton profileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

        private TetraServer.Friends.SearchResult.Row resultRow;

        private void Awake()
        {
            if (addButton != null)
                addButton.onClick.AddListener(OnAddClicked);
        }

        public void Setup(TetraServer.Friends.SearchResult.Row row)
        {
            resultRow = row;

            if (nameText != null)
                nameText.text = row.Info.Nickname;

            // مقداردهی Unique ID در UI
            if (uniqueIdText != null)
            {
                // می‌توانید یک پیشوند مثل "ID: " هم اضافه کنید، مثلا: "ID: " + row.Info.UniqueId
                uniqueIdText.text = string.IsNullOrEmpty(row.Info.UniqueId) ? "بدون آیدی" : row.Info.UniqueId;
            }

            if (statusText != null)
            {
                statusText.text = row.Info.IsOnline ? "آنلاین" : "آفلاین";
                statusText.color = row.Info.IsOnline ? Color.green : Color.gray;
            }

            // لود آواتار با سیستم چندحالته
            SetAvatarFromAccountInfo(row.Info);

            if (profileButton != null)
                profileButton.SetSearchResult(row);

            if (addButton != null)
            {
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
        }

        // ======================== Avatar ========================

        private void SetAvatarFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (info?.Avatar == null) return;
            SetAvatarFromFlexData(info.Avatar);
        }

        // سیستم هوشمند لود آواتار (پشتیبانی از فرمت‌های جدید و قدیمی سرور)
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
            if (avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null && avatarImage != null)
            {
                avatarImage.sprite = sprite;
            }
        }

        // ======================== Add Friend ========================

        private void OnAddClicked()
        {
            if (addButton == null) return;
            addButton.interactable = false;

            if (resultRow.State == TetraServer.FriendState.Requested)
            {
                TetraServer.Friends.AcceptFriendRequest(resultRow.Info.AccountId, (result) =>
                {
                    if (result.status == TetraServer.Friends.Result.Status.Successful)
                    {
                        addButton.GetComponentInChildren<Text>().text = "دوست است";
                    }
                    else
                    {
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
                    }
                    else
                    {
                        addButton.interactable = true;
                    }
                });
            }
        }
    }
}