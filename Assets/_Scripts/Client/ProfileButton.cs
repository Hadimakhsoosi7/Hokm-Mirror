using UnityEngine;
using UnityEngine.UI;
using Tetra;
using AccountInfo = Tetra.TetraServer.AccountInfo;
using FriendState = Tetra.TetraServer.FriendState;
using FriendEntry = Tetra.TetraServer.Friends.Friend;
using SearchResult = Tetra.TetraServer.Friends.SearchResult;

public class ProfileButton : MonoBehaviour
{
    [SerializeField] private bool openSelfOnClick = false;

    private string targetAccountId;
    private bool isReady;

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
        targetAccountId = TetraServer.AccountId;
        isReady = true;
    }

    public void SetFriend(FriendEntry friend)
    {
        if (friend?.Info == null) return;
        targetAccountId = friend.Info.AccountId;
        isReady = true;
    }

    public void SetSearchResult(SearchResult.Row row)
    {
        if (row?.Info == null) return;
        targetAccountId = row.Info.AccountId;
        isReady = true;
    }

    public void SetAccountInfo(AccountInfo info, FriendState state)
    {
        if (info == null) return;
        targetAccountId = info.AccountId;
        isReady = true;
    }

    public void SetLeaderboardRow(LeaderboardRow row)
    {
        if (row == null) return;
        targetAccountId = row.AccountId;
        isReady = true;
    }

    public void Clear()
    {
        targetAccountId = null;
        isReady = false;
    }

    private void OnClick()
    {
        if (!isReady || string.IsNullOrEmpty(targetAccountId)) return;
        if (ProfilePanelUI.Instance == null) return;

        ProfilePanelUI.Instance.OpenProfileFromNetwork(targetAccountId);
    }
}