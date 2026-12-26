using Newtonsoft.Json.Linq;
using RTLTMPro;
using System;
using System.Collections.Generic;
using System.Linq;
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
    [SerializeField] private RTLTextMeshPro nicknameText_Outline;
    [SerializeField] private RTLTextMeshPro nicknameText_Gold;
    [SerializeField] private RTLTextMeshPro uniqueIdText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private RTLTextMeshPro trophyText;
    [SerializeField] private RTLTextMeshPro totalGamesText;
    [SerializeField] private RTLTextMeshPro totalWinsText;
    [SerializeField] private RTLTextMeshPro dailyWinStreakText;
    [SerializeField] private RTLTextMeshPro palaceCompletionPercentText;

    [SerializeField] private Image avatarImage;

    [Header("Buttons")]
    [SerializeField] private GameObject btnEditProfile; // 🟢 دکمه جدید برای باز کردن پنل ویرایش
    [SerializeField] private GameObject btnRemoveFriend;
    [SerializeField] private GameObject btnSendRequest;
    [SerializeField] private GameObject btnRequestSent;
    [SerializeField] private GameObject btnOpenDonation; // 🟢 دکمه باز کردن پنل اهدا

    [Header("Sub Panels")]
    [SerializeField] private GameObject editProfilePanel; // 🟢 پنل جدید ویرایش پروفایل که به یک اسکریپت دیگر متصل می‌شود

    [Header("Database")]
    [SerializeField] private AvatarDatabase avatarDatabase;
    [SerializeField] private Tetra.BadgeDatabase badgeDatabase;

    [Header("Age Badge")]
    [SerializeField] private RTLTextMeshPro ageNumberText;
    [SerializeField] private RTLTextMeshPro ageUnitText;

    [Header("Badges")]
    [SerializeField] private ProfileBadgeSlot[] allBadgeSlots;

    [Header("Social Media")]
    [SerializeField] private GameObject socialLinksBGPanel;
    [SerializeField] private Button btnTelegramProfile;
    [SerializeField] private Button btnInstagramProfile;
    [SerializeField] private Button btnRubikaProfile;

    [Header("Clan")]
    [SerializeField] private GameObject playerClanBGPanel;
    [SerializeField] private RTLTextMeshPro clanNameText;
    [SerializeField] private RTLTextMeshPro clanTrophyText;
    private int profileLoadVersion;
    private ProfilePalaceDrawer palaceDrawer;
    private ProfilePalaceLikesUI palaceLikes;

    // 🟢 متغیرهای جدید برای سیستم گزارش تخلف
    [Header("Report System")]
    [SerializeField] private Button btnOptions;        // دکمه سه نقطه
    [SerializeField] private GameObject optionsMenu;  // منوی کوچکی که شامل دکمه گزارش است
    [SerializeField] private Button btnReport;        // دکمه "گزارش تخلف" داخل منو
    [SerializeField] private GameObject reportToast;  // پنل یا تکست پیغامی که میگه "گزارش ثبت شد"

    private bool isSelfProfile;
    private string targetAccountId;
    private FriendState currentFriendState;

    private string currentTelegramId = "";
    private string currentInstagramId = "";
    private string currentRubikaId = "";

    public static ProfilePanelUI Instance { get; private set; }
    internal bool IsOpen => profilePanel != null && profilePanel.activeInHierarchy;

    private void Awake()
    {
        Instance = this;
        if (profilePanel != null)
        {
            palaceDrawer = profilePanel.GetComponentInChildren<ProfilePalaceDrawer>(true);
            palaceLikes = profilePanel.GetComponentInChildren<ProfilePalaceLikesUI>(true);
            if (palaceLikes) palaceLikes.Clear();
        }
        ResolveOptionalPanels();
    }

    private void ResolveOptionalPanels()
    {
        if (profilePanel == null) return;
        foreach (Transform child in profilePanel.GetComponentsInChildren<Transform>(true))
        {
            if (playerClanBGPanel == null && child.name == "PlayerClanBGPanel")
                playerClanBGPanel = child.gameObject;
            if (socialLinksBGPanel == null && child.name == "SocilaLinksBGPanel")
                socialLinksBGPanel = child.gameObject;
            if (palaceCompletionPercentText == null && child.name == "PalacePercentTXT")
                palaceCompletionPercentText = child.GetComponent<RTLTextMeshPro>();
            if (dailyWinStreakText == null && child.name == "DailyStrikeCount")
                dailyWinStreakText = child.Find("WinCountTXT")?.GetComponent<RTLTextMeshPro>();
        }

        if (playerClanBGPanel == null) return;
        Transform nameLabel = playerClanBGPanel.transform.Find("ClanNameTXT")
            ?? playerClanBGPanel.transform.Find("Text - RTLTMP");
        Transform trophyLabel = playerClanBGPanel.transform.Find("ClanCupbar/Text - RTLTMP");
        if (clanNameText == null && nameLabel != null)
            clanNameText = nameLabel.GetComponent<RTLTextMeshPro>();
        if (clanTrophyText == null && trophyLabel != null)
            clanTrophyText = trophyLabel.GetComponent<RTLTextMeshPro>();
    }

    private void SetClan(string clanName, double trophies, bool hasClan)
    {
        if (clanNameText != null) clanNameText.text = hasClan ? clanName : "";
        if (clanTrophyText != null) clanTrophyText.text = hasClan ? trophies.ToString("N0") : "";
        if (playerClanBGPanel != null) playerClanBGPanel.SetActive(hasClan);
    }

    private void LoadClanData(string accountId, int loadVersion)
    {
        ResolveOptionalPanels();
        SetClan("", 0, false);
        if (accountId == TetraServer.AccountId)
        {
            SetClan(TetraServer.Clan.Name, TetraServer.Clan.TotalResourceValue, TetraServer.Clan.Exist);
        }

        TetraServer.AccountProfile.Get(accountId, profile =>
        {
            if (this == null || loadVersion != profileLoadVersion) return;
            var clan = profile.ClanInfo;
            SetClan(clan?.Name, clan?.TotalResourceValue ?? 0,
                clan != null && !string.IsNullOrEmpty(clan.ClanId));
        }, error => GameLog.LogWarning("[ProfilePanelUI] Failed to load clan: " + error), gameObject);
    }

    private void Start()
    {
        // 🟢 بایند کردن دکمه‌های گزارش
        if (btnOptions != null)
            btnOptions.onClick.AddListener(OnClick_Options);

        if (btnReport != null)
            btnReport.onClick.AddListener(OnClick_Report);

        if (btnOpenDonation != null)
        {
            btnOpenDonation.GetComponent<Button>().onClick.AddListener(OnClick_OpenDonation);
        }

        if (optionsMenu != null) optionsMenu.SetActive(false);
        if (reportToast != null) reportToast.SetActive(false);

        if (btnTelegramProfile != null) btnTelegramProfile.onClick.AddListener(OnClick_Telegram);
        if (btnInstagramProfile != null) btnInstagramProfile.onClick.AddListener(OnClick_Instagram);
        if (btnRubikaProfile != null) btnRubikaProfile.onClick.AddListener(OnClick_Rubika);
    }

    private void LoadSocialMediaData(FlexData socialData, bool isPremium)
    {
        if (socialData != null && isPremium)
        {
            currentTelegramId = socialData["Telegram"].asStringDef("").Trim();
            currentInstagramId = socialData["Instagram"].asStringDef("").Trim();
            currentRubikaId = socialData["Rubika"].asStringDef("").Trim();
        }
        else
        {
            currentTelegramId = "";
            currentInstagramId = "";
            currentRubikaId = "";
        }

        if (btnTelegramProfile != null) btnTelegramProfile.gameObject.SetActive(!string.IsNullOrEmpty(currentTelegramId));
        if (btnInstagramProfile != null) btnInstagramProfile.gameObject.SetActive(!string.IsNullOrEmpty(currentInstagramId));
        if (btnRubikaProfile != null) btnRubikaProfile.gameObject.SetActive(!string.IsNullOrEmpty(currentRubikaId));
        bool hasVisibleSocialLink =
            (btnTelegramProfile != null && btnTelegramProfile.gameObject.activeSelf) ||
            (btnInstagramProfile != null && btnInstagramProfile.gameObject.activeSelf) ||
            (btnRubikaProfile != null && btnRubikaProfile.gameObject.activeSelf);
        if (socialLinksBGPanel != null) socialLinksBGPanel.SetActive(hasVisibleSocialLink);
    }

    public void OpenProfileFromNetwork(string accountId)
    {
        if (string.IsNullOrEmpty(accountId)) return;

        int loadVersion = ++profileLoadVersion;
        if (palaceLikes) palaceLikes.Clear();
        if (palaceDrawer) palaceDrawer.ShowPalace(null);
        LoadClanData(accountId, loadVersion);

        profilePanel.transform.SetAsLastSibling();
        AutoPanelAnimator.OpenPopup(profilePanel, suspendInputs: true);

        // 🟢 قبل از لود، مطمئن می‌شویم منوی گزینه‌ها بسته است
        if (optionsMenu != null) optionsMenu.SetActive(false);

        if (loadingObj != null) loadingObj.SetActive(true);
        if (contentObj != null) contentObj.SetActive(false);

        ProfileManager.FetchUserProfileNetwork(accountId, (networkData) =>
        {
            if (this == null || loadVersion != profileLoadVersion) return;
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

                int trophy = profileFlex["Progress"]["Trophy"].asIntDef(0);
                SetProgress(ProfileManager.GetRemoteLevel(profileFlex), trophy);

                int totalGames = profileFlex["Stats"]["TotalGames"].asIntDef(0);
                int totalWins = profileFlex["Stats"]["TotalWins"].asIntDef(0);
                SetStats(totalGames, totalWins);
                if (dailyWinStreakText)
                    dailyWinStreakText.text = profileFlex["Stats"]["DailyWinStreak"].asIntDef(0).ToString();
                SetPalaceCompletionPercent(profileFlex);

                int dayOld = networkData["user"]["day_old"].asIntDef(1);
                SetAgeBadge(dayOld);

                UpdateBadgesUI(profileFlex["Badges"]);

                LoadSocialMediaData(profileFlex["SocialMedia"], isPremium);

                FriendState state = GetFriendState(accountId);
                RefreshButtons(state, isSelfProfile);

                if (contentObj != null) contentObj.SetActive(true);
                if (palaceDrawer) palaceDrawer.ShowPalace(profileFlex, isSelfProfile);
                if (palaceLikes) palaceLikes.Show(accountId);
            }
            else
            {
                GameLog.LogWarning("[ProfilePanelUI] Failed to load profile from network.");
                Close();
            }
        });
    }

    public void ShowSelfProfile()
    {
        string accountId = TetraServer.AccountId;
        int loadVersion = ++profileLoadVersion;
        if (palaceLikes) palaceLikes.Clear();
        if (palaceDrawer) palaceDrawer.ShowPalace(null);
        LoadClanData(accountId, loadVersion);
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
        if (dailyWinStreakText)
        {
            dailyWinStreakText.text = "–";
            DailyWinStreakSync.Fetch(count =>
            {
                if (this && loadVersion == profileLoadVersion && dailyWinStreakText)
                    dailyWinStreakText.text = count.ToString();
            });
        }
        SetPalaceCompletionPercent(TetraServer.ProfileFlexData);

        SetAgeBadge(1);

        UpdateBadgesUI(TetraServer.ProfileFlexData["Badges"]);

        LoadSocialMediaData(TetraServer.ProfileFlexData["SocialMedia"], isSelfPremium);

        RefreshButtons(FriendState.NotRelate, true);
        profilePanel.transform.SetAsLastSibling();
        AutoPanelAnimator.OpenPopup(profilePanel, suspendInputs: true);

        if ((palaceDrawer || palaceCompletionPercentText || palaceLikes) && !string.IsNullOrEmpty(accountId))
        {
            ProfileManager.FetchUserProfileNetwork(accountId, networkData =>
            {
                if (this == null || loadVersion != profileLoadVersion || !profilePanel.activeInHierarchy) return;
                if (palaceDrawer) palaceDrawer.ShowPalace(networkData?["user"]["profile"], true);
                if (palaceLikes && networkData != null) palaceLikes.Show(accountId);
                if (networkData != null) SetPalaceCompletionPercent(networkData["user"]["profile"]);
            });
        }
    }

    private void OnClick_Telegram()
    {
        if (string.IsNullOrEmpty(currentTelegramId)) return;
        string cleanId = currentTelegramId.Replace("@", "");

        Application.OpenURL("tg://resolve?domain=" + cleanId);
    }

    private void OnClick_Instagram()
    {
        if (string.IsNullOrEmpty(currentInstagramId)) return;
        string cleanId = currentInstagramId.Replace("@", "");
        Application.OpenURL("https://instagram.com/" + cleanId);
    }

    private void OnClick_Rubika()
    {
        if (string.IsNullOrEmpty(currentRubikaId)) return;
        string cleanId = currentRubikaId.Replace("@", "");
        Application.OpenURL("https://rubika.ir/" + cleanId);
    }

    private void RefreshButtons(FriendState state, bool selfMode)
    {
        currentFriendState = state;

        if (btnEditProfile != null) btnEditProfile.SetActive(false);
        btnRemoveFriend.SetActive(false);
        btnSendRequest.SetActive(false);
        btnRequestSent.SetActive(false);

        // 🟢 دکمه سه نقطه فقط زمانی نشان داده می‌شود که پروفایل متعلق به خودمان نباشد
        if (btnOptions != null)
            btnOptions.gameObject.SetActive(!selfMode);
        if (btnOpenDonation != null)
            btnOpenDonation.SetActive(!selfMode); // فقط برای پروفایل دیگران روشن باشد

        if (selfMode)
        {
            if (btnEditProfile != null) btnEditProfile.SetActive(true);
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

    // 🟢 متد باز کردن پنل اهدا
    public void OnClick_OpenDonation()
    {
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId))
            return;

        if (DonationPanelUI.Instance != null)
        {
            // بستن منوی سه‌نقطه در صورت باز بودن
            if (optionsMenu != null) optionsMenu.SetActive(false);

            // باز کردن پنل اهدا
            DonationPanelUI.Instance.OpenPanel(targetAccountId);
        }
        else
        {
            Debug.LogError("[ProfilePanelUI] DonationPanelUI.Instance is null!");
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
        if (isSelfProfile || string.IsNullOrEmpty(targetAccountId)) return;

        // ۲. گرفتن دلیل و ارسال گزارش به تترا (Report.Account)
        string accountId = targetAccountId;
        ReportReasonPopup.Show("گزارش بازیکن", (reason, done) =>
            ReportService.ReportAccount(accountId, reason, ok => { done(ok); if (ok) ShowReportToast(); }));
    }

    private void ShowReportToast()
    {
        if (this == null) return;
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
    }

    // 🟢 متد جدید برای باز کردن پنل ویرایش پروفایل
    public void OnClick_OpenEditProfile()
    {
        if (!isSelfProfile) return;

        if (editProfilePanel != null)
        {
            AutoPanelAnimator.OpenPopup(editProfilePanel);

            // اگر نیاز داری پنل اصلی پروفایل همزمان بسته بشه، خط زیر رو از کامنت خارج کن:
            Close(); 
        }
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

    public void CloseImmediately()
    {
        ++profileLoadVersion;
        if (palaceLikes) palaceLikes.Clear();
        if (palaceDrawer) palaceDrawer.ShowPalace(null);
        if (optionsMenu != null) optionsMenu.SetActive(false);
        if (profilePanel == null) return;
        LeanTween.cancel(profilePanel);
        profilePanel.SetActive(false);
    }

    public void Close()
    {
        ++profileLoadVersion;
        if (palaceLikes) palaceLikes.Clear();
        if (palaceDrawer) palaceDrawer.ShowPalace(null);
        if (profilePanel != null)
        {
            AutoPanelAnimator animator = profilePanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                AutoPanelAnimator.ClosePopup(profilePanel);
            }
        }
    }

    private void SetNickname(string nickname, bool isPremium = false)
    {
        if (nicknameText != null && nicknameText_Outline != null && nicknameText_Gold != null)
        {
            nicknameText.text = string.IsNullOrEmpty(nickname) ? "---" : nickname;
            nicknameText_Outline.text = string.IsNullOrEmpty(nickname) ? "---" : nickname;
            nicknameText_Gold.text = string.IsNullOrEmpty(nickname) ? "---" : nickname;

            nicknameText_Outline.gameObject.SetActive(isPremium);
            nicknameText_Gold.gameObject.SetActive(isPremium);
            nicknameText.gameObject.SetActive(!isPremium);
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

    private void SetProgress(int? level, int trophy)
    {
        if (levelText != null)
            levelText.text = level?.ToString() ?? "—";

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

    private void SetPalaceCompletionPercent(FlexData profile)
    {
        if (palaceCompletionPercentText == null) return;

        int percent = profile["Stats"]["PalaceCompletionPercent"].asIntDef(0);
        palaceCompletionPercentText.text = $"{percent}%";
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

        if (totalDays < 45)
        {
            number = 1;
            unit = "ماه";
        }
        else if (totalDays < 365)
        {
            number = Mathf.CeilToInt(totalDays / 30f);
            unit = "ماه";
        }
        else
        {
            number = Mathf.CeilToInt(totalDays / 365f);
            unit = "سال";
        }

        if (ageNumberText != null)
            ageNumberText.text = number.ToString();

        if (ageUnitText != null)
            ageUnitText.text = unit;
    }

    private void UpdateBadgesUI(FlexData badgesData)
    {
        if (allBadgeSlots == null || badgeDatabase == null) return;

        JObject badgesJson = null;
        if (badgesData != null)
        {
            badgesJson = badgesData.ToJObject();
        }

        var badgesToSort = new List<(Tetra.BadgeDefinition Def, int Count)>();

        foreach (var badgeDef in badgeDatabase.Badges)
        {
            int count = 0;
            if (badgesJson != null && badgesJson[badgeDef.BadgeId] != null)
            {
                count = badgesJson[badgeDef.BadgeId].Value<int>();
            }
            badgesToSort.Add((badgeDef, count));
        }

        var sortedBadges = badgesToSort
            .OrderByDescending(b => b.Count > 0)
            .ThenBy(b => b.Def.Priority)
            .ToList();

        for (int i = 0; i < allBadgeSlots.Length; i++)
        {
            if (i < sortedBadges.Count)
            {
                allBadgeSlots[i].gameObject.SetActive(true);

                allBadgeSlots[i].badgeId = sortedBadges[i].Def.BadgeId;

                allBadgeSlots[i].Setup(sortedBadges[i].Count, sortedBadges[i].Def);
            }
            else
            {
                allBadgeSlots[i].gameObject.SetActive(false);
            }
        }
    }
}
