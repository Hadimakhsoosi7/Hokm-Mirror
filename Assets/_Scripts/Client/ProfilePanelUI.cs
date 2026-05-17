using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System;
using RTLTMPro;

using FriendState = Tetra.TetraServer.FriendState;
using AccountInfo = Tetra.TetraServer.AccountInfo;
using FriendEntry = Tetra.TetraServer.Friends.Friend;
using SearchResult = Tetra.TetraServer.Friends.SearchResult;
using FriendResult = Tetra.TetraServer.Friends.Result;

public class ProfilePanelUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject profilePanel;

    [Header("Profile Info")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private RTLTextMeshPro trophyText; // اضافه شدن تروفی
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
    }

    // ========================  Show Profile  ========================

    public void ShowSelfProfile()
    {
        isSelfProfile = true;
        targetAccountId = TetraServer.AccountId;

        SetNickname(TetraServer.Nickname);
        SetAvatar(ProfileManager.CurrentAvatarKey);

        // نمایش لول و تروفی خودمان با استفاده از ProgressManager
        SetProgress(ProgressManager.CurrentLevel, ProgressManager.Trophy);

        RefreshButtons(FriendState.NotRelate, true);
        profilePanel.SetActive(true);
    }

    public void ShowFriendProfile(FriendEntry friend)
    {
        if (friend?.Info == null) return;

        isSelfProfile = false;
        targetAccountId = friend.Info.AccountId;

        SetNickname(friend.Info.Nickname);
        SetAvatarFromAccountInfo(friend.Info);
        SetProgressFromAccountInfo(friend.Info); // نمایش لول و تروفی دوست
        RefreshButtons(FriendState.Accepted, false);

        profilePanel.SetActive(true);
    }

    public void ShowSearchResultProfile(SearchResult.Row row)
    {
        if (row?.Info == null) return;

        isSelfProfile = false;
        targetAccountId = row.Info.AccountId;

        SetNickname(row.Info.Nickname);
        SetAvatarFromAccountInfo(row.Info);
        SetProgressFromAccountInfo(row.Info); // نمایش لول و تروفی جستجو
        RefreshButtons(row.State, false);

        profilePanel.SetActive(true);
    }

    public void ShowProfile(AccountInfo info, FriendState state, bool isSelf = false)
    {
        if (info == null) return;

        isSelfProfile = isSelf;
        targetAccountId = info.AccountId;

        SetNickname(info.Nickname);
        SetAvatarFromAccountInfo(info);
        SetProgressFromAccountInfo(info); // نمایش لول و تروفی
        RefreshButtons(state, isSelfProfile);

        profilePanel.SetActive(true);
    }

    public void ShowLeaderboardProfile(string accountId, string nickname, FlexData avatarData, FriendState state, int level, int trophy)
    {
        if (string.IsNullOrEmpty(accountId)) return;

        isSelfProfile = false;
        targetAccountId = accountId;

        SetNickname(nickname);
        SetAvatarFromFlexData(avatarData);
        SetProgress(level, trophy); // لول و تروفی مخصوص لیدربورد
        RefreshButtons(state, false);

        profilePanel.SetActive(true);
    }

    // ========================  Button State  ========================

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

    // ========================  OnClick Handlers  ========================

    public void OnClick_Edit()
    {
        if (!isSelfProfile) return;
        OpenAvatarSelection();
    }

    public void OnClick_SendFriendRequest()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        // دکمه را موقتاً غیرفعال می‌کنیم تا کاربر نتواند اسپم کلیک کند
        var btn = btnSendRequest.GetComponent<Button>();
        if (btn != null) btn.interactable = false;

        // اگر طرف مقابل به ما درخواست داده بود، الان باید Accept کنیم
        if (currentFriendState == FriendState.Requested)
        {
            TetraServer.Friends.AcceptFriendRequest(targetAccountId, (result) =>
            {
                if (btn != null) btn.interactable = true;
                if (result.status == FriendResult.Status.Successful)
                    RefreshButtons(FriendState.Accepted, false);
            }, this);
        }
        else // در غیر این صورت درخواست دوستی می‌فرستیم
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

        // جلوگیری از اسپم کلیک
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

    // ========================  Open / Close  ========================

    public void Open()
    {
        ShowSelfProfile();
    }

    public void Close()
    {
        profilePanel.SetActive(false);
    }

    // ========================  UI Helpers  ========================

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

    // آپدیت همزمان لول و تروفی
    private void SetProgress(int level, int trophy)
    {
        if (levelText != null)
            levelText.text = level.ToString();

        if (trophyText != null)
            trophyText.text = trophy.ToString("N0"); // نمایش فرمت شده (مثلا 1,200)
    }

    private void SetProgressFromAccountInfo(AccountInfo info)
    {
        if (info == null || info.Avatar == null) return;

        int level = 1;
        int trophy = 0;

        try
        {
            // حالا دقیقاً از گروه Stats اطلاعات را می‌خوانیم
            trophy = info.Avatar["Stats"]["Trophy"].asIntDef(0);
            int xp = info.Avatar["Stats"]["XP"].asIntDef(0);

            level = ProgressManager.GetLevelFromTotalXP(xp);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ProfilePanel] Could not read stats from avatar");
        }

        SetProgress(level, trophy);
    }

    private void SetAvatarFromAccountInfo(AccountInfo info)
    {
        if (info?.Avatar == null) return;
        SetAvatarFromFlexData(info.Avatar);
    }

    private void SetAvatarFromFlexData(FlexData avatarData)
    {
        if (avatarData == null) return;

        // خواندن فرمت جدید و تمیز ما (از گروه Appearance)
        string avatarKey = avatarData["Appearance"]["Selected"].asString;

        if (!string.IsNullOrEmpty(avatarKey))
        {
            SetAvatar(avatarKey);
        }
    }

    // ========================  Static Helper  ========================

    public static FriendState GetFriendState(string accountId)
    {
        if (string.IsNullOrEmpty(accountId) || accountId == TetraServer.AccountId)
            return FriendState.NotRelate;

        var friend = TetraServer.Friends.Members.Find(f =>
            f.Info != null && f.Info.AccountId == accountId);

        return friend != null ? FriendState.Accepted : FriendState.NotRelate;
    }
}