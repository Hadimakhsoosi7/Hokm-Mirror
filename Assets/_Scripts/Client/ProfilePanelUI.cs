using Newtonsoft.Json.Linq;
using RTLTMPro;
using System;
using System.Xml;
using Tetra;
using Tetra.Data;
using UnityEngine;
using UnityEngine.UI;
using AccountInfo = Tetra.TetraServer.AccountInfo;
using FriendEntry = Tetra.TetraServer.Friends.Friend;
using FriendResult = Tetra.TetraServer.Friends.Result;
using FriendState = Tetra.TetraServer.FriendState;
using SearchResult = Tetra.TetraServer.Friends.SearchResult;

public class ProfilePanelUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject profilePanel;

    [Header("Profile Info")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private RTLTextMeshPro uniqueIdText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private RTLTextMeshPro trophyText;

    // 🟢 متغیرهای جدید برای آمار بازی‌ها
    [SerializeField] private RTLTextMeshPro totalGamesText;
    [SerializeField] private RTLTextMeshPro totalWinsText;

    [SerializeField] private Image avatarImage;

    [Header("Buttons")]
    [SerializeField] private GameObject btnEdit;
    [SerializeField] private GameObject btnRemoveFriend;
    [SerializeField] private GameObject btnSendRequest;
    [SerializeField] private GameObject btnRequestSent;
    [SerializeField] private Button avatarChangeButton;

    [Header("Sub Panels")]
    [SerializeField] private GameObject avatarSelectionPanel;

    [Header("Database")]
    [SerializeField] private AvatarDatabase avatarDatabase;

    private bool isSelfProfile;
    private string targetAccountId;
    private FriendState currentFriendState;

    public static ProfilePanelUI Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (avatarChangeButton != null)
            avatarChangeButton.onClick.AddListener(OpenAvatarSelection);
    }

    public void OpenAvatarSelection()
    {
        if (avatarSelectionPanel != null)
            avatarSelectionPanel.SetActive(true);
        Close();
    }

    public void ShowSelfProfile()
    {
        isSelfProfile = true;
        targetAccountId = TetraServer.AccountId;

        SetNickname(TetraServer.Nickname);
        SetUniqueId(TetraServer.UniqueId);
        SetAvatar(ProfileManager.CurrentAvatarKey);

        SetProgress(ProgressManager.CurrentLevel, ProgressManager.Trophy);

        // 🟢 خواندن آمار خودمان از پروفایل
        int totalGames = TetraServer.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);
        int totalWins = TetraServer.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
        SetStats(totalGames, totalWins);

        RefreshButtons(FriendState.NotRelate, true);
        profilePanel.SetActive(true);
    }

    public void ShowFriendProfile(FriendEntry friend)
    {
        if (friend?.Info == null) return;

        isSelfProfile = false;
        targetAccountId = friend.Info.AccountId;

        SetNickname(friend.Info.Nickname);
        SetUniqueId(friend.Info.UniqueId);
        SetAvatarFromAccountInfo(friend.Info);
        SetProgressFromAccountInfo(friend.Info);
        RefreshButtons(FriendState.Accepted, false);

        profilePanel.SetActive(true);
    }

    public void ShowSearchResultProfile(SearchResult.Row row)
    {
        if (row?.Info == null) return;

        isSelfProfile = false;
        targetAccountId = row.Info.AccountId;

        SetNickname(row.Info.Nickname);
        SetUniqueId(row.Info.UniqueId);
        SetAvatarFromAccountInfo(row.Info);
        SetProgressFromAccountInfo(row.Info);
        RefreshButtons(row.State, false);

        profilePanel.SetActive(true);
    }

    public void ShowProfile(AccountInfo info, FriendState state, bool isSelf = false)
    {
        if (info == null) return;

        isSelfProfile = isSelf;
        targetAccountId = info.AccountId;

        SetNickname(info.Nickname);
        SetUniqueId(info.UniqueId);
        SetAvatarFromAccountInfo(info);
        SetProgressFromAccountInfo(info);
        RefreshButtons(state, isSelfProfile);

        profilePanel.SetActive(true);
    }

    public void ShowLeaderboardProfile(string accountId, string uniqueId, string nickname, FlexData avatarData, FriendState state, int level, int trophy)
    {
        if (string.IsNullOrEmpty(accountId)) return;

        isSelfProfile = false;
        targetAccountId = accountId;

        SetNickname(nickname);
        SetUniqueId(uniqueId);
        SetAvatarFromFlexData(avatarData);
        SetProgress(level, trophy);

        // 🟢 استخراج آمار از دیتای دریافتی لیدربورد
        int totalGames = 0;
        int totalWins = 0;
        if (avatarData != null)
        {
            totalGames = avatarData["Stats"]["TotalGames"].asIntDef(0);
            totalWins = avatarData["Stats"]["TotalWins"].asIntDef(0);
        }
        SetStats(totalGames, totalWins);

        RefreshButtons(state, false);

        profilePanel.SetActive(true);
    }

    private void RefreshButtons(FriendState state, bool selfMode)
    {
        currentFriendState = state;

        btnEdit.SetActive(false);
        btnRemoveFriend.SetActive(false);
        btnSendRequest.SetActive(false);
        btnRequestSent.SetActive(false);

        if (avatarChangeButton != null)
            avatarChangeButton.gameObject.SetActive(selfMode);

        if (selfMode)
        {
            btnEdit.SetActive(true);
            return;
        }

        switch (state)
        {
            case FriendState.Accepted:
                btnRemoveFriend.SetActive(true);
                break;
            case FriendState.RequestPending:
                btnRequestSent.SetActive(true);
                break;
            case FriendState.Requested:
            case FriendState.Rejected:
            case FriendState.NotRelate:
            default:
                btnSendRequest.SetActive(true);
                break;
        }
    }

    public void OnClick_Edit()
    {
        if (!isSelfProfile) return;
        OpenAvatarSelection();
    }

    public void OnClick_SendFriendRequest()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        var btn = btnSendRequest.GetComponent<Button>();
        if (btn != null) btn.interactable = false;

        if (currentFriendState == FriendState.Requested)
        {
            TetraServer.Friends.AcceptFriendRequest(targetAccountId, (result) =>
            {
                if (btn != null) btn.interactable = true;
                if (result.status == FriendResult.Status.Successful)
                    RefreshButtons(FriendState.Accepted, false);
            }, this);
        }
        else
        {
            TetraServer.Friends.SendFriendRequest(targetAccountId, (result) =>
            {
                if (btn != null) btn.interactable = true;
                if (result.status == FriendResult.Status.Successful)
                    RefreshButtons(FriendState.RequestPending, false);
            }, this);
        }
    }

    public void OnClick_RemoveFriend()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        var btn = btnRemoveFriend.GetComponent<Button>();
        if (btn != null) btn.interactable = false;

        TetraServer.Friends.RemoveFriend(targetAccountId, (result) =>
        {
            if (btn != null) btn.interactable = true;
            if (result.status == FriendResult.Status.Successful)
                RefreshButtons(FriendState.NotRelate, false);
        }, this);
    }

    public void OnClick_CancelRequest()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        var btn = btnRequestSent.GetComponent<Button>();
        if (btn != null) btn.interactable = false;

        TetraServer.Friends.CancellFriendRequest(targetAccountId, (result) =>
        {
            if (btn != null) btn.interactable = true;
            if (result.status == FriendResult.Status.Successful)
                RefreshButtons(FriendState.NotRelate, false);
        }, this);
    }

    public void Open()
    {
        ShowSelfProfile();
    }

    public void Close()
    {
        if (profilePanel != null)
        {
            AutoPanelAnimator animator = profilePanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                profilePanel.SetActive(false);
            }
        }
    }

    private void SetNickname(string nickname)
    {
        if (nicknameText != null)
            nicknameText.text = string.IsNullOrEmpty(nickname) ? "---" : nickname;
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null) return;
        if (string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
            avatarImage.sprite = sprite;
    }

    private void SetProgress(int level, int trophy)
    {
        if (levelText != null)
            levelText.text = level.ToString();

        if (trophyText != null)
            trophyText.text = trophy.ToString("N0");
    }

    // 🟢 متد جدید برای تنظیم متن‌های مربوط به برد و بازی
    private void SetStats(int totalGames, int totalWins)
    {
        if (totalGamesText != null)
            totalGamesText.text = totalGames.ToString("N0");

        if (totalWinsText != null)
            totalWinsText.text = totalWins.ToString("N0");
    }

    private void SetProgressFromAccountInfo(AccountInfo info)
    {
        if (info == null || info.Avatar == null) return;

        int level = 1;
        int trophy = 0;
        int totalGames = 0;
        int totalWins = 0;

        try
        {
            trophy = info.Avatar["Stats"]["Trophy"].asIntDef(0);
            int xp = info.Avatar["Stats"]["XP"].asIntDef(0);

            // 🟢 گرفتن اطلاعات آمار
            totalGames = info.Avatar["Stats"]["TotalGames"].asIntDef(0);
            totalWins = info.Avatar["Stats"]["TotalWins"].asIntDef(0);

            level = ProgressManager.GetLevelFromTotalXP(xp);
        }
        catch (Exception)
        {
            Debug.LogWarning("[ProfilePanel] Could not read stats from avatar");
        }

        SetProgress(level, trophy);
        SetStats(totalGames, totalWins);
    }

    private void SetAvatarFromAccountInfo(AccountInfo info)
    {
        if (info?.Avatar == null) return;
        SetAvatarFromFlexData(info.Avatar);
    }

    private void SetAvatarFromFlexData(FlexData avatarData)
    {
        if (avatarData == null) return;

        string avatarKey = avatarData["Appearance"]["Selected"].asString;

        if (!string.IsNullOrEmpty(avatarKey))
        {
            SetAvatar(avatarKey);
        }
    }

    public static FriendState GetFriendState(string accountId)
    {
        if (string.IsNullOrEmpty(accountId) || accountId == TetraServer.AccountId)
            return FriendState.NotRelate;

        var friend = TetraServer.Friends.Members.Find(f =>
            f.Info != null && f.Info.AccountId == accountId);

        return friend != null ? FriendState.Accepted : FriendState.NotRelate;
    }

    private void SetUniqueId(string uniqueId)
    {
        if (uniqueIdText != null)
            uniqueIdText.text = string.IsNullOrEmpty(uniqueId) ? "---" : "#" + uniqueId;
    }
}