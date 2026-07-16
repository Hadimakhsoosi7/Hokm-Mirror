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
    [SerializeField] private GameObject contentObj; 

    [Header("Profile Info")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private RTLTextMeshPro uniqueIdText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private RTLTextMeshPro trophyText;
    [SerializeField] private RTLTextMeshPro totalGamesText;
    [SerializeField] private RTLTextMeshPro totalWinsText;
    [SerializeField] private GoldenPlayerName goldenNameEffect;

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

    // 🟢 متغیرهای جدید برای سیستم گزارش تخلف
    [Header("Report System")]
    [SerializeField] private Button btnOptions;       // دکمه سه نقطه
    [SerializeField] private GameObject optionsMenu;  // منوی کوچکی که شامل دکمه گزارش است
    [SerializeField] private Button btnReport;        // دکمه "گزارش تخلف" داخل منو
    [SerializeField] private GameObject reportToast;  // پنل یا تکست پیغامی که میگه "گزارش ثبت شد"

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

        // 🟢 بایند کردن دکمه‌های گزارش
        if (btnOptions != null)
            btnOptions.onClick.AddListener(OnClick_Options);

        if (btnReport != null)
            btnReport.onClick.AddListener(OnClick_Report);

        // مخفی کردن منوها در شروع
        if (optionsMenu != null) optionsMenu.SetActive(false);
        if (reportToast != null) reportToast.SetActive(false);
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

        // 🟢 قبل از لود، مطمئن می‌شویم منوی گزینه‌ها بسته است
        if (optionsMenu != null) optionsMenu.SetActive(false);

        if (loadingObj != null) loadingObj.SetActive(true);
        if (contentObj != null) contentObj.SetActive(false);

        ProfileManager.FetchUserProfileNetwork(accountId, (networkData) =>
        {
            if (loadingObj != null) loadingObj.SetActive(false);

            if (networkData != null)
            {
                isSelfProfile = (accountId == TetraServer.AccountId);
                targetAccountId = accountId;

                FlexData profileFlex = networkData["user"]["profile"];

                bool isPremium = profileFlex["GoldenPath"]["IsPremium"].asIntDef(0) == 1;
                SetNickname(networkData["user"]["nickname"].asString, isPremium);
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

        // 🟢 اطمینان از بسته بودن منوی گزینه‌ها
        if (optionsMenu != null) optionsMenu.SetActive(false);

        if (loadingObj != null) loadingObj.SetActive(false);
        if (contentObj != null) contentObj.SetActive(true);

        bool isSelfPremium = TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1;
        SetNickname(TetraServer.Nickname, isSelfPremium);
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

        // 🟢 دکمه سه نقطه فقط زمانی نشان داده می‌شود که پروفایل متعلق به خودمان نباشد
        if (btnOptions != null)
            btnOptions.gameObject.SetActive(!selfMode);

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

    // 🟢 متد باز و بسته کردن منوی سه نقطه
    public void OnClick_Options()
    {
        if (optionsMenu != null)
        {
            optionsMenu.SetActive(!optionsMenu.activeSelf);
        }
    }

    // 🟢 متد اجرای گزارش و نمایش پیغام
    public void OnClick_Report()
    {
        // ۱. بستن منوی گزینه‌ها
        if (optionsMenu != null) optionsMenu.SetActive(false);

        // ۲. نمایش پیغام گزارش ثبت شد
        if (reportToast != null)
        {
            reportToast.SetActive(true);

            // لغو دستورات قبلی (اگر کاربر پشت سر هم کلیک کرد)
            LeanTween.cancel(reportToast);

            // ۳. مخفی کردن پیغام بعد از ۱ ثانیه
            LeanTween.delayedCall(reportToast, 1f, () =>
            {
                if (reportToast != null) reportToast.SetActive(false);
            });
        }

        // در اینجا می‌توانی کد مربوط به ارسال درخواست گزارش به سرور تترا را هم اضافه کنی
        // مثال: TetraServer.ReportUser(targetAccountId, "Violation");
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

    private void SetNickname(string nickname, bool isPremium = false)
    {
        if (nicknameText != null)
            nicknameText.text = string.IsNullOrEmpty(nickname) ? "---" : nickname;

        if (goldenNameEffect != null)
        {
            goldenNameEffect.SetGoldenStatus(isPremium);
        }
        else if (nicknameText != null)
        {
            var fallbackEffect = nicknameText.GetComponent<GoldenPlayerName>();
            if (fallbackEffect != null)
                fallbackEffect.SetGoldenStatus(isPremium);
        }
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

            Tetra.BadgeDefinition badgeDef = null;
            if (badgeDatabase != null)
            {
                badgeDef = badgeDatabase.GetBadge(slot.badgeId);

                if (badgeDef == null)
                {
                    Debug.LogWarning($"Badge with ID '{slot.badgeId}' not found in BadgeDatabase!");
                }
            }

            slot.Setup(count, badgeDef);
        }
    }
}