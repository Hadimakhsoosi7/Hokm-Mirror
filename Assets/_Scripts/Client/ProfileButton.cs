using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;
using System;

using AccountInfo = Tetra.TetraServer.AccountInfo;
using FriendState = Tetra.TetraServer.FriendState;
using FriendEntry = Tetra.TetraServer.Friends.Friend;
using SearchResult = Tetra.TetraServer.Friends.SearchResult;

public class ProfileButton : MonoBehaviour
{
    [SerializeField] private bool openSelfOnClick = false;

    private AccountInfo cachedInfo;
    private FriendState cachedState;
    private bool isSelf;
    private bool isReady;

    private bool useRawData;
    private string rawAccountId;
    private string rawUniqueId; // <--- متغیر جدید برای ذخیره UniqueId
    private string rawNickname;
    private FlexData rawAvatar;
    private int rawLevel;
    private int rawTrophy;

    private void Awake()
    {
        var btn = GetComponent<Button>();
        if (btn != null)
            btn.onClick.AddListener(OnClick);

        if (openSelfOnClick)
            SetAsSelf();
    }

    public void SetAsSelf()
    {
        useRawData = false;
        isSelf = true;
        isReady = true;
    }

    public void SetFriend(FriendEntry friend)
    {
        if (friend?.Info == null) return;

        cachedInfo = friend.Info;
        cachedState = FriendState.Accepted;
        useRawData = false;
        isSelf = false;
        isReady = true;
    }

    public void SetSearchResult(SearchResult.Row row)
    {
        if (row?.Info == null) return;

        cachedInfo = row.Info;
        cachedState = row.State;
        useRawData = false;
        isSelf = false;
        isReady = true;
    }

    public void SetAccountInfo(AccountInfo info, FriendState state)
    {
        if (info == null) return;

        cachedInfo = info;
        cachedState = state;
        useRawData = false;
        isSelf = false;
        isReady = true;
    }

    public void SetLeaderboardRow(LeaderboardRow row)
    {
        if (row == null) return;

        rawAccountId = row.AccountId;
        rawUniqueId = row.UniqueId; // <--- گرفتن UniqueId از ردیف لیدربورد
        rawNickname = row.Nickname;

        // تروفی (کاپ) همان Score در ردیف لیدربورد است
        rawTrophy = row.Score;
        rawLevel = 1; // مقدار پیش‌فرض

        // سیستم هوشمند پارس کردن دیتای آواتار و استخراج لول
        if (!string.IsNullOrEmpty(row.AvatarFlexData) && row.AvatarFlexData != "{}" && row.AvatarFlexData != "null")
        {
            try
            {
                if (row.AvatarFlexData.Trim().StartsWith("{"))
                {
                    // 🟢 فرمت جدید: دیتای جیسون را کامل به FlexData تبدیل می‌کنیم
                    rawAvatar = FlexData.Parse(row.AvatarFlexData);

                    // استخراج لول از روی XP
                    int xp = rawAvatar["Stats"]["XP"].asIntDef(0);
                    if (xp > 0)
                    {
                        rawLevel = ProgressManager.GetLevelFromTotalXP(xp);
                    }
                }
                else
                {
                    // 🟠 فرمت قدیمی: سرور فقط یک اسم فرستاده است
                    rawAvatar = new FlexData();
                    rawAvatar["Appearance"]["Selected"].asString = row.AvatarFlexData.Trim();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProfileButton] Parse error: {e.Message}");
                rawAvatar = new FlexData();
            }
        }
        else
        {
            rawAvatar = new FlexData();
        }

        cachedState = ProfilePanelUI.GetFriendState(row.AccountId);
        useRawData = true;
        isSelf = (row.AccountId == TetraServer.AccountId);
        isReady = true;
    }

    private void OnClick()
    {
        if (!isReady) return;
        if (ProfilePanelUI.Instance == null) return;

        if (isSelf)
        {
            ProfilePanelUI.Instance.ShowSelfProfile();
        }
        else if (useRawData)
        {
            // <--- پاس دادن rawUniqueId به عنوان پارامتر دوم
            ProfilePanelUI.Instance.ShowLeaderboardProfile(rawAccountId, rawUniqueId, rawNickname, rawAvatar, cachedState, rawLevel, rawTrophy);
        }
        else
        {
            ProfilePanelUI.Instance.ShowProfile(cachedInfo, cachedState, false);
        }
    }
}