using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using RTLTMPro;

namespace Hokm.UI
{
    public class SearchResultItemUI : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private RTLTextMeshPro nameText;
        [SerializeField] private RTLTextMeshPro statusText;
        [SerializeField] private RTLTextMeshPro uniqueIdText;
        [SerializeField] private RTLTextMeshPro levelText; // <--- متغیر جدید برای نمایش لول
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
                uniqueIdText.text = string.IsNullOrEmpty(row.Info.UniqueId) ? "بدون آیدی" : row.Info.UniqueId;
            }

            if (statusText != null)
            {
                statusText.text = row.Info.IsOnline ? "آنلاین" : "آفلاین";
                statusText.color = row.Info.IsOnline ? Color.green : Color.gray;
            }

            // لود آواتار با سیستم جدید
            SetAvatarFromAccountInfo(row.Info);

            // محاسبه و نمایش لول
            SetLevelFromAccountInfo(row.Info);

            if (profileButton != null)
                profileButton.SetSearchResult(row);

            if (addButton != null)
            {
                switch (row.State)
                {
                    case TetraServer.FriendState.Accepted:
                        addButton.GetComponentInChildren<Text>().text = RTLLocalizationStudio.SourceTextIndex.Translate("دوست است");
                        addButton.interactable = false;
                        break;
                    case TetraServer.FriendState.RequestPending:
                        addButton.GetComponentInChildren<Text>().text = RTLLocalizationStudio.SourceTextIndex.Translate("درخواست ارسال شده");
                        addButton.interactable = false;
                        break;
                    case TetraServer.FriendState.Requested:
                        addButton.GetComponentInChildren<Text>().text = RTLLocalizationStudio.SourceTextIndex.Translate("پذیرش درخواست");
                        addButton.interactable = true;
                        break;
                    default:
                        addButton.GetComponentInChildren<Text>().text = RTLLocalizationStudio.SourceTextIndex.Translate("افزودن");
                        addButton.interactable = true;
                        break;
                }
            }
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
            if (avatarDatabase == null || string.IsNullOrEmpty(avatarKey)) return;

            Sprite sprite = avatarDatabase.GetSprite(avatarKey);
            if (sprite != null && avatarImage != null)
            {
                avatarImage.sprite = sprite;
            }
        }

        private void SetLevelFromAccountInfo(TetraServer.AccountInfo info)
        {
            if (levelText != null)
                levelText.text = ProfileManager.GetRemoteLevel(info?.Avatar)?.ToString() ?? "—";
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
                        AnalyticsManager.Track("friend_accepted");
                        addButton.GetComponentInChildren<Text>().text = RTLLocalizationStudio.SourceTextIndex.Translate("دوست است");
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
                        AnalyticsManager.Track("friend_requested");
                        addButton.GetComponentInChildren<Text>().text = RTLLocalizationStudio.SourceTextIndex.Translate("درخواست ارسال شده");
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
