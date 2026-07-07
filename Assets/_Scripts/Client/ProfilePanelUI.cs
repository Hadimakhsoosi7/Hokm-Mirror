using Newtonsoft.Json.Linq;
using RTLTMPro;
using System;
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

    [Header("Loading UI")]
    [SerializeField] private GameObject loadingObj;
    [SerializeField] private GameObject contentObj; // محتوای پروفایل که هنگام لود شدن باید مخفی باشد

    [Header("Profile Info")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private RTLTextMeshPro uniqueIdText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private RTLTextMeshPro trophyText;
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
    [SerializeField] private Tetra.BadgeDatabase badgeDatabase;

    [Header("Age Badge")]
    [SerializeField] private RTLTextMeshPro ageNumberText;
    [SerializeField] private RTLTextMeshPro ageUnitText;

    [Header("Badges")]
    [SerializeField] private ProfileBadgeSlot[] allBadgeSlots;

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

    public void OpenProfileFromNetwork(string accountId)
    {
        if (string.IsNullOrEmpty(accountId)) return;

        profilePanel.SetActive(true);

        if (loadingObj != null) loadingObj.SetActive(true);
        if (contentObj != null) contentObj.SetActive(false);

        ProfileManager.FetchUserProfileNetwork(accountId, (networkData) =>
        {
            if (loadingObj != null) loadingObj.SetActive(false);

            if (networkData != null)
            {
                // 🟢 اینجا بررسی می‌کنیم که آیا این پروفایلی که از سرور آمده مال خودمان است؟
                isSelfProfile = (accountId == TetraServer.AccountId);
                targetAccountId = accountId;

                FlexData profileFlex = networkData["user"]["profile"];

                SetNickname(networkData["user"]["nickname"].asString);
                SetUniqueId(networkData["user"]["id"].asString);
                SetAvatarFromFlexData(profileFlex);

                int xp = profileFlex["Progress"]["XP"].asIntDef(0);
                int trophy = profileFlex["Progress"]["Trophy"].asIntDef(0);
                int level = ProgressManager.GetLevelFromTotalXP(xp);
                SetProgress(level, trophy);

                int totalGames = profileFlex["Stats"]["TotalGames"].asIntDef(0);
                int totalWins = profileFlex["Stats"]["TotalWins"].asIntDef(0);
                SetStats(totalGames, totalWins);

                int dayOld = networkData["user"]["day_old"].asIntDef(1);
                SetAgeBadge(dayOld);

                UpdateBadgesUI(profileFlex["Badges"]);

                FriendState state = GetFriendState(accountId);
                // 🟢 متغیر isSelfProfile را به عنوان ورودی دوم می‌فرستیم تا دکمه‌ها درست چیده شوند
                RefreshButtons(state, isSelfProfile);

                if (contentObj != null) contentObj.SetActive(true);
            }
            else
            {
                Debug.LogWarning("[ProfilePanelUI] Failed to load profile from network.");
                Close();
            }
        });
    }

    public void ShowSelfProfile()
    {
        isSelfProfile = true;
        targetAccountId = TetraServer.AccountId;

        if (loadingObj != null) loadingObj.SetActive(false);
        if (contentObj != null) contentObj.SetActive(true);

        SetNickname(TetraServer.Nickname);
        SetUniqueId(TetraServer.UniqueId);
        SetAvatar(ProfileManager.CurrentAvatarKey);

        SetProgress(ProgressManager.CurrentLevel, ProgressManager.Trophy);

        int totalGames = TetraServer.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);
        int totalWins = TetraServer.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
        SetStats(totalGames, totalWins);

        SetAgeBadge(1);

        UpdateBadgesUI(TetraServer.ProfileFlexData["Badges"]);

        RefreshButtons(FriendState.NotRelate, true);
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
        OpenProfileFromNetwork(TetraServer.AccountId);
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

    private void SetUniqueId(string uniqueId)
    {
        if (uniqueIdText != null)
            uniqueIdText.text = string.IsNullOrEmpty(uniqueId) ? "---" : "#" + uniqueId;
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null) return;
        if (string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
            avatarImage.sprite = sprite;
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

    private void SetProgress(int level, int trophy)
    {
        if (levelText != null)
            levelText.text = level.ToString();

        if (trophyText != null)
            trophyText.text = trophy.ToString("N0");
    }

    private void SetStats(int totalGames, int totalWins)
    {
        if (totalGamesText != null)
            totalGamesText.text = totalGames.ToString("N0");

        if (totalWinsText != null)
            totalWinsText.text = totalWins.ToString("N0");
    }

    public static FriendState GetFriendState(string accountId)
    {
        if (string.IsNullOrEmpty(accountId) || accountId == TetraServer.AccountId)
            return FriendState.NotRelate;

        var friend = TetraServer.Friends.Members.Find(f =>
            f.Info != null && f.Info.AccountId == accountId);

        return friend != null ? FriendState.Accepted : FriendState.NotRelate;
    }

    private void SetAgeBadge(int totalDays)
    {
        int number;
        string unit;

        if (totalDays < 30)
        {
            number = Mathf.Max(1, totalDays);
            unit = "روز";
        }
        else if (totalDays < 365)
        {
            number = totalDays / 30;
            unit = "ماه";
        }
        else
        {
            number = totalDays / 365;
            unit = "سال";
        }

        if (ageNumberText != null)
            ageNumberText.text = number.ToString();

        if (ageUnitText != null)
            ageUnitText.text = unit;
    }

    private void UpdateBadgesUI(FlexData badgesData)
    {
        if (allBadgeSlots == null) return;

        JObject badgesJson = null;
        if (badgesData != null)
        {
            badgesJson = badgesData.ToJObject();
        }

        foreach (var slot in allBadgeSlots)
        {
            if (slot == null) continue;

            int count = 0;

            if (badgesJson != null && badgesJson[slot.badgeId] != null)
            {
                count = badgesJson[slot.badgeId].Value<int>();
            }

            // 🟢 پیدا کردن عکس بج از روی دیتابیس
            Sprite badgeSprite = null;
            if (badgeDatabase != null)
            {
                var badgeDefinition = badgeDatabase.GetBadge(slot.badgeId);
                if (badgeDefinition != null)
                {
                    badgeSprite = badgeDefinition.BadgeIcon;
                }
                else
                {
                    Debug.LogWarning($"Badge with ID '{slot.badgeId}' not found in BadgeDatabase!");
                }
            }

            // 🟢 ارسال هر دو (تعداد و عکس) به اسلات
            slot.Setup(count, badgeSprite);
        }
    }
}