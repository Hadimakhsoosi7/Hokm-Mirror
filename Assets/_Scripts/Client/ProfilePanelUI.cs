using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System;
using RTLTMPro;

using FriendState  = Tetra.TetraServer.FriendState;
using AccountInfo  = Tetra.TetraServer.AccountInfo;
using FriendEntry  = Tetra.TetraServer.Friends.Friend;
using SearchResult = Tetra.TetraServer.Friends.SearchResult;
using FriendResult = Tetra.TetraServer.Friends.Result;

public class ProfilePanelUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject profilePanel;

    [Header("Profile Info")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private RTLTextMeshPro scoreText;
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

    // 🆕 متد باز کردن پنل انتخاب آواتار
    public void OpenAvatarSelection()
    {
        if (avatarSelectionPanel != null)
            avatarSelectionPanel.SetActive(true);
    }

    // ========================  Show Profile  ========================

    public void ShowSelfProfile()
    {
        isSelfProfile   = true;
        targetAccountId = TetraServer.AccountId;

        SetNickname(TetraServer.Nickname);
        SetAvatar(ProfileManager.CurrentAvatarKey);
        SetAvatarFromFlexData(TetraServer.Avatar);
        RefreshButtons(FriendState.NotRelate, true);

        profilePanel.SetActive(true);
    }

    public void ShowFriendProfile(FriendEntry friend)
    {
        if (friend?.Info == null) return;

        isSelfProfile   = false;
        targetAccountId = friend.Info.AccountId;

        SetNickname(friend.Info.Nickname);
        SetAvatarFromAccountInfo(friend.Info);
        RefreshButtons(FriendState.Accepted, false);

        profilePanel.SetActive(true);
    }

    public void ShowSearchResultProfile(SearchResult.Row row)
    {
        if (row?.Info == null) return;

        isSelfProfile   = false;
        targetAccountId = row.Info.AccountId;

        SetNickname(row.Info.Nickname);
        SetAvatarFromAccountInfo(row.Info);
        RefreshButtons(row.State, false);

        profilePanel.SetActive(true);
    }

    public void ShowProfile(AccountInfo info, FriendState state, bool isSelf = false)
    {
        if (info == null) return;

        isSelfProfile   = isSelf;
        targetAccountId = info.AccountId;

        SetNickname(info.Nickname);
        SetAvatarFromAccountInfo(info);
        RefreshButtons(state, isSelfProfile);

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

        // 🆕 دکمه تغییر آواتار فقط برای پروفایل خودمون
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
        // میتونی اینجا پنل تنظیمات رو باز کنی
        OpenAvatarSelection();
    }

    public void OnClick_SendFriendRequest()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        TetraServer.Friends.SendFriendRequest(targetAccountId, (result) =>
        {
            if (result.status == FriendResult.Status.Successful)
                RefreshButtons(FriendState.RequestPending, false);
        }, this);
    }

    public void OnClick_RemoveFriend()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        TetraServer.Friends.RemoveFriend(targetAccountId, (result) =>
        {
            if (result.status == FriendResult.Status.Successful)
                RefreshButtons(FriendState.NotRelate, false);
        }, this);
    }

    public void OnClick_CancelRequest()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        TetraServer.Friends.CancellFriendRequest(targetAccountId, (result) =>
        {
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

    // Avatar stored as FlexData JSON: {"avatar_cat_01": true}
    private void SetAvatarFromAccountInfo(AccountInfo info)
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
            Debug.LogWarning($"[ProfilePanel] Avatar parse error: {e.Message}");
        }
    }

    public void ShowLeaderboardProfile(string accountId, string nickname, FlexData avatarData, FriendState state)
    {
        if (string.IsNullOrEmpty(accountId)) return;

        isSelfProfile   = false;
        targetAccountId = accountId;

        SetNickname(nickname);
        SetAvatarFromFlexData(avatarData);
        RefreshButtons(state, false);

        profilePanel.SetActive(true);
    }

    // ========================  Static Helper  ========================

    // Check friend state from local Members list
    public static FriendState GetFriendState(string accountId)
    {
        if (string.IsNullOrEmpty(accountId) || accountId == TetraServer.AccountId)
            return FriendState.NotRelate;

        var friend = TetraServer.Friends.Members.Find(f =>
            f.Info != null && f.Info.AccountId == accountId);

        return friend != null ? FriendState.Accepted : FriendState.NotRelate;
    }
}