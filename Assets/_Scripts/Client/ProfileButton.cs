using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;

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
    private string rawNickname;
    private FlexData rawAvatar;
    private int rawLevel;
    private int rawTrophy; // اضافه شدن تروفی

    private void Awake()
    {
        var btn = GetComponent<Button>();
        if (btn != null)
            btn.onClick.AddListener(OnClick);

        if (openSelfOnClick)
            SetAsSelf();
    }

    // ======================== Set Methods ========================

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
        rawNickname = row.Nickname;
        rawAvatar = row.AvatarFlexData;

        // دریافت تروفی از Score لیدربورد تترا
        rawTrophy = row.Score;
        rawLevel = 1; // مقدار پیش‌فرض تا زمانی که لول را از سرور دریافت کنید

        cachedState = ProfilePanelUI.GetFriendState(row.AccountId);
        useRawData = true;
        isSelf = (row.AccountId == TetraServer.AccountId);
        isReady = true;
    }

    // ======================== OnClick ========================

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
            // پاس دادن اطلاعات از جمله تروفی به پنل
            ProfilePanelUI.Instance.ShowLeaderboardProfile(rawAccountId, rawNickname, rawAvatar, cachedState, rawLevel, rawTrophy);
        }
        else
        {
            ProfilePanelUI.Instance.ShowProfile(cachedInfo, cachedState, false);
        }
    }
}