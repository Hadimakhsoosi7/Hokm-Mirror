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
        [SerializeField] private Button addButton;
        [SerializeField] private ProfileButton profileButton;
        [SerializeField] private AvatarDatabase avatarDatabase;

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

            // ✅ لود آواتار
            SetAvatarFromAccountInfo(row.Info);

            // Wire up ProfileButton
            if (profileButton != null)
            {
                profileButton.SetSearchResult(row);
                Debug.Log($"[SearchResultItemUI] ✅ SetSearchResult called for '{row.Info.Nickname}'");
            }
            else
            {
                Debug.LogError("[SearchResultItemUI] ❌ profileButton is NULL!");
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
                Debug.LogWarning($"[SearchResultItemUI] Avatar parse error: {e.Message}");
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

        // ======================== Add Friend ========================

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
