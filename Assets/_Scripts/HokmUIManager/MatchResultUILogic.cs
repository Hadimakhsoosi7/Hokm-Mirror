using Hokm;
using System;
using System.Collections;
using Tetra;
using UnityEngine;

public class MatchResultUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;
    private bool isReturningToMenu = false;

    private MatchRematch rematch;

    private int actualTrophyChange = 0;
    private int actualCoinChange = 0;
    private int actualXpChange = 0;
    private int? accountXpBeforeMatch;
    private UnityEngine.UI.Image wonChest;
    private GameObject wonChestBackground, wonChestRay;

    public MatchResultUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        if (ProgressManager.UsesAccountProgression)
        {
            int xp = TetraServer.ProfileFlexData["Progress"][ProgressManager.XpField].asIntDef(-1);
            if (xp >= 0) accountXpBeforeMatch = xp;
        }
        session.OnMatchOver += HandleMatchOver;
        session.OnMatchXpConfirmed += ShowConfirmedXp;
        session.OnTrophyResult += ShowTrophyResult;
        if (ui.winPanel)
        {
            var panel = ui.winPanel.transform.Find("GameWonPanel");
            if (panel)
            {
                wonChest = panel.Find("ChestWon_BG/ChestWon")?.GetComponent<UnityEngine.UI.Image>();
                wonChestBackground = panel.Find("ChestWon_BG")?.gameObject;
                wonChestRay = panel.Find("ChestWonRay")?.gameObject;
            }
        }
        PrepareWinChest(null);
        UpdateResultPanel(ui.winPanel, 0, 0);
        UpdateResultPanel(ui.losePanel, 0, 0);
        ArrangeButtons(false);

        if (ui.backToMenuButtons != null)
        {
            foreach (var btn in ui.backToMenuButtons)
                if (btn != null) btn.onClick.AddListener(OnBackToMenu);
        }
    }

    public void Dispose()
    {
        session.OnMatchOver -= HandleMatchOver;
        session.OnMatchXpConfirmed -= ShowConfirmedXp;
        session.OnTrophyResult -= ShowTrophyResult;

        if (ui.backToMenuButtons != null)
        {
            foreach (var btn in ui.backToMenuButtons)
                if (btn != null) btn.onClick.RemoveListener(OnBackToMenu);
        }
    }

    private void PrepareWinChest(string type)
    {
        var sprite = type switch
        {
            "Wooden" => ui.woodenWonChest,
            "Silver" => ui.silverWonChest,
            "Golden" => ui.goldenWonChest,
            "Magical" => ui.magicalWonChest,
            _ => null
        };
        if (wonChest && sprite) wonChest.sprite = sprite;
        if (wonChestBackground) wonChestBackground.SetActive(sprite != null);
        if (wonChestRay) wonChestRay.SetActive(sprite != null);
    }

    private void ShowTrophyResult(int? delta)
    {
        actualTrophyChange = delta ?? 0;
        if (ProgressManager.UsesAccountProgression &&
            (bool?)session.MatchReceipt?["IsWinner"] == true &&
            (int?)session.MatchReceipt?["CoinsGiven"] is int coins)
        {
            actualCoinChange = coins;
            if (ui.winCoinsText) ui.winCoinsText.text = $"+{coins}";
        }
        string value = delta.HasValue ? delta.Value.ToString("+0;-0;0") : "—";
        if (ui.winTrophyText) ui.winTrophyText.text = value;
        if (ui.loseTrophyText) ui.loseTrophyText.text = value;
    }

    private void ShowConfirmedXp(int xp)
    {
        actualXpChange = xp;
        string label = $"+{xp} XP";
        if (ui.winXpText != null) ui.winXpText.text = label;
        if (ui.loseXpText != null) ui.loseXpText.text = label;
    }

    private static void UpdateResultPanel(GameObject panel, int ourScore, int opponentsScore)
    {
        if (panel == null) return;
        foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
        {
            if (child.name != "GameResultsPanel" && child.name != "GameResultPanelBG") continue;
            foreach (TMPro.TMP_Text label in child.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                switch (label.name.TrimStart('.'))
                {
                    case "OurHandsWon":
                    case "OurHandsWonTXT":
                        label.text = ourScore.ToString();
                        break;
                    case "OpponentsHandsWon":
                    case "OpponentsHandsWonTXT":
                        label.text = opponentsScore.ToString();
                        break;
                }
            }
        }
    }

    private void ArrangeButtons(bool showChat)
    {
        MatchResultButtons.Arrange(ui.winPanel, showChat, rematch);
        MatchResultButtons.Arrange(ui.losePanel, showChat, rematch);
    }

    private void HandleMatchOver(int winningTeam)
    {
        int myTeam = session.MyPlayerIndex % 2;
        bool didIWin = (myTeam == winningTeam);

        int ourScore = myTeam == 0 ? session.Team0MatchScore : session.Team1MatchScore;
        int opponentsScore = myTeam == 0 ? session.Team1MatchScore : session.Team0MatchScore;
        UpdateResultPanel(ui.winPanel, ourScore, opponentsScore);
        UpdateResultPanel(ui.losePanel, ourScore, opponentsScore);

        int winner1 = winningTeam, winner2 = winningTeam + 2;
        int loser1 = 1 - winningTeam, loser2 = (1 - winningTeam) + 2;

        if (session.IsLiarsMode)
        {
            // One winner; the loser slots show the next two players after them.
            int winner = session.LiarsWinnerIndex;
            didIWin = session.MyPlayerIndex == winner;
            winner1 = winner2 = winner;
            loser1 = (winner + 1) % 4;
            loser2 = (winner + 2) % 4;
        }

        int winningScore = (winningTeam == 0) ? session.Team0MatchScore : session.Team1MatchScore;
        int losingScore = (winningTeam == 0) ? session.Team1MatchScore : session.Team0MatchScore;

        // 🟢 بررسی بازی دوستانه
        string mode = PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty);
        bool modern = ProgressManager.UsesAccountProgression;
        bool isFriendly = MatchmakingManager.IsFriendlyMatch || (modern && mode == "Friendly");
        bool givesRewards = !isFriendly;

        bool canRematch = !isFriendly && !session.IsFriendlySession && !session.IsTutorial &&
                          !session.IsSandboxMode;
        if (canRematch && rematch == null) rematch = MatchRematch.Create(ui, OnBackToMenu);
        ArrangeButtons(!isFriendly && session.IsMatchChatAvailable);

        bool givesAccountXp = !modern || ProgressManager.IsRewardTable(mode);

        if (didIWin)
        {
            SetAvatarsAndNames(ui.winPanelWinnerAvatars, ui.winPanelLoserAvatars, ui.winPanelWinnerNames, ui.winPanelLoserNames, winner1, winner2, loser1, loser2);
            if (ui.winPanelWinnerScoreText != null) ui.winPanelWinnerScoreText.text = winningScore.ToString();
            if (ui.winPanelLoserScoreText != null) ui.winPanelLoserScoreText.text = losingScore.ToString();

            if (givesRewards)
            {
                // === منطق بازی عادی (برد) ===
                GameModeConfig activeMode = TableConfigManager.GetActiveMode();
                int baseCoin = 0;

                if (activeMode != null)
                {
                    baseCoin = activeMode.rewardAmount;
                }
                else
                {
                    Debug.LogError("[Result] Active table reward config is unavailable after reconnect.");
                }

                float multiplier = 1.0f;
                try
                {
                    var boosterData = TetraServer.ClientFlexData["Booster"];
                    DateTime expiryTime = boosterData["ExpiryTime"].asDatetimeDef(DateTime.MinValue);

                    if (DateTime.UtcNow < expiryTime)
                    {
                        multiplier = boosterData["Multiplier"].asFloatDef(1.0f);
                    }
                }
                catch (Exception e)
                {
                    GameLog.LogWarning("Failed to parse booster data on match result: " + e.Message);
                }

                actualCoinChange = (int)(baseCoin * multiplier);

                if (ui.winCoinsText != null) ui.winCoinsText.text = $"+{actualCoinChange}";
                if (ProgressManager.UsesAccountProgression)
                {
                    if (ui.winXpText != null) ui.winXpText.text = "در حال ثبت XP…";
                }
                else ShowConfirmedXp((int)((activeMode != null ? activeMode.xpReward : 0) * multiplier));
            }
        }
        else
        {
            SetAvatarsAndNames(ui.losePanelWinnerAvatars, ui.losePanelLoserAvatars, ui.losePanelWinnerNames, ui.losePanelLoserNames, winner1, winner2, loser1, loser2);
            if (ui.losePanelWinnerScoreText != null) ui.losePanelWinnerScoreText.text = winningScore.ToString();
            if (ui.losePanelLoserScoreText != null) ui.losePanelLoserScoreText.text = losingScore.ToString();

            if (givesRewards)
            {
                // === منطق بازی عادی (باخت) ===
                GameModeConfig activeMode = TableConfigManager.GetActiveMode();
                actualCoinChange = 0;

                if (ProgressManager.UsesAccountProgression)
                {
                    if (ui.loseXpText != null) ui.loseXpText.text = "در حال ثبت XP…";
                }
                else ShowConfirmedXp(activeMode != null ? activeMode.xpReward : 0);
            }
        }

        if (givesRewards)
        {
            if (!givesAccountXp)
            {
                if (ui.winXpText) ui.winXpText.text = string.Empty;
                if (ui.loseXpText) ui.loseXpText.text = string.Empty;
            }
            if (session.ConfirmedTrophyChange.HasValue) ShowTrophyResult(session.ConfirmedTrophyChange);
            else
            {
                if (ui.winTrophyText) ui.winTrophyText.text = "…";
                if (ui.loseTrophyText) ui.loseTrophyText.text = "…";
            }
        }

        if (givesRewards && session.ConfirmedMatchXp.HasValue) ShowConfirmedXp(session.ConfirmedMatchXp.Value);

        // 🟢 تنظیمات نهایی UI برای مخفی/نمایش دادن المان‌های بازی دوستانه
        if (!givesRewards)
        {
            actualCoinChange = 0;
            actualXpChange = 0;
            actualTrophyChange = 0;
            foreach (var label in new[] { ui.winCoinsText, ui.winXpText, ui.winTrophyText, ui.loseXpText, ui.loseTrophyText })
                if (label != null) label.text = string.Empty;
        }

        if (isFriendly)
        {
            if (ui.friendlyWinText != null) ui.friendlyWinText.text = "یه برد شیرین دوستانه! 😎✌️";
            if (ui.friendlyLoseText != null) ui.friendlyLoseText.text = "بازی قشنگی بود، فدای سرت! 😉🤝";
        }

        // پنهان کردن یا نمایش دادن اِلمان‌ها
        if (ui.friendlyMatchHideElements != null)
        {
            foreach (var el in ui.friendlyMatchHideElements)
                if (el != null) el.SetActive(givesRewards);
        }

        if (ui.friendlyWinMessageObject != null)
            ui.friendlyWinMessageObject.SetActive(isFriendly && didIWin);

        if (ui.friendlyLoseMessageObject != null)
            ui.friendlyLoseMessageObject.SetActive(isFriendly && !didIWin);

        if (ui.losePanel) ui.losePanel.SetActive(!didIWin);
        if (!didIWin && ui.losePanel && !session.IsTutorial) PlayerEngagementAnalytics.ResultShown(false);
        if (ui.winPanel)
        {
            if (!didIWin)
                ui.winPanel.SetActive(false);
            else if (modern && givesRewards && givesAccountXp && !session.IsMatchChestResolved &&
                HokmGameSession.CanReachPalaceAfterMatch(accountXpBeforeMatch ?? ProgressManager.XP,
                    session.ConfirmedMatchXp ?? ProgressManager.GetMatchAccountXp(mode)))
                ui.StartCoroutine(ShowWinAfterChestResult());
            else
                ShowWinPanel();
        }

        // تنظیمات چت صوتی در پایان بازی
        if (isFriendly) ui.matchVoiceController?.DisableFriendlyResultVoice();
        else if (ui.matchVoiceController != null)
        {
            string sessionId = session.ClientFlexData["MatchInfo"]["ChatRoomId"].asString;

            if (!string.IsNullOrEmpty(sessionId))
            {
                ui.matchVoiceController.gameObject.SetActive(true);
                ui.matchVoiceController.SetupMatchVoice(sessionId);
            }
        }
    }

    private IEnumerator ShowWinAfterChestResult()
    {
        float deadline = Time.unscaledTime + 4f;
        yield return new WaitUntil(() => session.IsMatchChestResolved ||
            !TetraServer.IsOnline || Time.unscaledTime >= deadline);
        ShowWinPanel();
    }

    private void ShowWinPanel()
    {
        PrepareWinChest(session.ConfirmedMatchChestType);
        if (!string.IsNullOrEmpty(session.ConfirmedMatchChestType)) AnalyticsManager.Track("chest_result_shown", new { type = session.ConfirmedMatchChestType });
        WinConfetti.Attach(ui.winPanel);
        ui.winPanel.SetActive(true);
        if (!session.IsTutorial) PlayerEngagementAnalytics.ResultShown(true);
    }

    private void SetAvatarsAndNames(UnityEngine.UI.Image[] winAvs, UnityEngine.UI.Image[] loseAvs, TMPro.TextMeshProUGUI[] winNames, TMPro.TextMeshProUGUI[] loseNames, int w1, int w2, int l1, int l2)
    {
        if (winAvs != null && winAvs.Length >= 2) { winAvs[0].sprite = ui.GetPlayerAvatarSprite(w1); winAvs[1].sprite = ui.GetPlayerAvatarSprite(w2); }
        if (loseAvs != null && loseAvs.Length >= 2) { loseAvs[0].sprite = ui.GetPlayerAvatarSprite(l1); loseAvs[1].sprite = ui.GetPlayerAvatarSprite(l2); }
        if (winNames != null && winNames.Length >= 2) { winNames[0].text = ui.GetPlayerNickname(w1); winNames[1].text = ui.GetPlayerNickname(w2); }
        if (loseNames != null && loseNames.Length >= 2) { loseNames[0].text = ui.GetPlayerNickname(l1); loseNames[1].text = ui.GetPlayerNickname(l2); }

        // Liars has a single winner, so its second winner slot is hidden.
        if (w1 == w2)
        {
            if (winAvs != null && winAvs.Length >= 2 && winAvs[1] != null) winAvs[1].gameObject.SetActive(false);
            if (winNames != null && winNames.Length >= 2 && winNames[1] != null) winNames[1].gameObject.SetActive(false);
        }
    }

    private void OnBackToMenu()
    {
        if (isReturningToMenu) return;
        isReturningToMenu = true;
        PlayerEngagementAnalytics.EndResult("menu");
        GameLog.Log("[ExitTrace] Result exit pressed; target=" + ui.mainMenuSceneName);

        bool didIWin = ui.winPanel != null && ui.winPanel.activeSelf;

        RewardTransitionData.HasPendingRewards = true;
        RewardTransitionData.IsWin = didIWin;
        RewardTransitionData.AccountXpBeforeMatch = accountXpBeforeMatch;
        RewardTransitionData.MatchXpConfirmed = session.ConfirmedMatchXp.HasValue;
        RewardTransitionData.DeferMatchChestAnimation = didIWin &&
            ProgressManager.UsesAccountProgression;

        // در بازی دوستانه این مقادیر دقیقاً صفر پاس داده می‌شوند
        RewardTransitionData.Coins = actualCoinChange;
        RewardTransitionData.XP = actualXpChange;
        RewardTransitionData.Trophies = actualTrophyChange;

        PlayerEngagementAnalytics.Loading(ui.mainMenuSceneName);
        UnityEngine.SceneManagement.SceneManager.LoadScene(ui.mainMenuSceneName);
        GameLog.Log("[ExitTrace] Result LoadScene returned");
    }
}
