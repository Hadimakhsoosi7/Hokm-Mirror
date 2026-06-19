using Hokm;
using System;
using Tetra;
using UnityEngine;

public class MatchResultUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;
    private bool isReturningToMenu = false;

    private int actualTrophyChange = 0;
    private int actualCoinChange = 0;
    private int actualXpChange = 0;

    public MatchResultUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        session.OnMatchOver += HandleMatchOver;

        if (ui.backToMenuButtons != null)
        {
            foreach (var btn in ui.backToMenuButtons)
                if (btn != null) btn.onClick.AddListener(OnBackToMenu);
        }
    }

    public void Dispose()
    {
        session.OnMatchOver -= HandleMatchOver;

        if (ui.backToMenuButtons != null)
        {
            foreach (var btn in ui.backToMenuButtons)
                if (btn != null) btn.onClick.RemoveListener(OnBackToMenu);
        }
    }

    private void HandleMatchOver(int winningTeam)
    {
        int myTeam = session.MyPlayerIndex % 2;
        bool didIWin = (myTeam == winningTeam);

        if (ui.winPanel != null) ui.winPanel.SetActive(didIWin);
        if (ui.losePanel != null) ui.losePanel.SetActive(!didIWin);

        int winner1 = winningTeam, winner2 = winningTeam + 2;
        int loser1 = 1 - winningTeam, loser2 = (1 - winningTeam) + 2;

        int winningScore = (winningTeam == 0) ? session.Team0MatchScore : session.Team1MatchScore;
        int losingScore = (winningTeam == 0) ? session.Team1MatchScore : session.Team0MatchScore;

        if (didIWin)
        {
            SetAvatarsAndNames(ui.winPanelWinnerAvatars, ui.winPanelLoserAvatars, ui.winPanelWinnerNames, ui.winPanelLoserNames, winner1, winner2, loser1, loser2);
            if (ui.winPanelWinnerScoreText != null) ui.winPanelWinnerScoreText.text = winningScore.ToString();
            if (ui.winPanelLoserScoreText != null) ui.winPanelLoserScoreText.text = losingScore.ToString();

            // === مقداردهی پیش‌فرض (در صورتی که CurrentMode نال باشد) ===
            int baseCoin = 250;
            int baseXp = 15;
            int baseTrophy = 50;

            if (MatchmakingManager.CurrentMode != null)
            {
                baseCoin = MatchmakingManager.CurrentMode.rewardAmount;
                baseXp = MatchmakingManager.CurrentMode.xpReward;
                baseTrophy = MatchmakingManager.CurrentMode.winTrophy;
            }
            else
            {
                Debug.LogWarning("[Result] CurrentMode is NULL! Using fallback values.");
            }

            // خواندن مقدار ضریب بوستر کاربر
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
                Debug.LogWarning("Failed to parse booster data on match result: " + e.Message);
            }

            // اعمال ضریب فقط روی سکه و XP
            actualCoinChange = (int)(baseCoin * multiplier);
            actualXpChange = (int)(baseXp * multiplier);
            actualTrophyChange = baseTrophy; // تروفی ثابت می‌ماند

            // آپدیت UI برد
            if (ui.winCoinsText != null) ui.winCoinsText.text = $"+{actualCoinChange}";
            if (ui.winXpText != null) ui.winXpText.text = $"+{actualXpChange} XP";
            if (ui.winTrophyText != null) ui.winTrophyText.text = $"+{actualTrophyChange}";
        }
        else
        {
            SetAvatarsAndNames(ui.losePanelWinnerAvatars, ui.losePanelLoserAvatars, ui.losePanelWinnerNames, ui.losePanelLoserNames, winner1, winner2, loser1, loser2);
            if (ui.losePanelWinnerScoreText != null) ui.losePanelWinnerScoreText.text = winningScore.ToString();
            if (ui.losePanelLoserScoreText != null) ui.losePanelLoserScoreText.text = losingScore.ToString();

            // === مقداردهی پیش‌فرض (در صورتی که CurrentMode نال باشد) ===
            int basePenalty = 25;
            int baseXp = 15;

            if (MatchmakingManager.CurrentMode != null)
            {
                basePenalty = MatchmakingManager.CurrentMode.loseTrophyPenalty;
                baseXp = MatchmakingManager.CurrentMode.xpReward;
            }

            int finalPenalty = basePenalty;
            int currentTrophies = TetraServer.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);

            if (currentTrophies <= 500)
            {
                finalPenalty = 0;
            }
            else if (currentTrophies < 1000)
            {
                float multiplier = (currentTrophies - 500) / 500f;
                finalPenalty = (int)(basePenalty * multiplier);
            }

            actualTrophyChange = Math.Min(currentTrophies, finalPenalty);
            actualCoinChange = 0;
            actualXpChange = baseXp;

            // آپدیت UI باخت (اینجا در کد اصلی شما فراموش شده بود که در تمام حالت‌ها ست شود)
            if (ui.loseXpText != null) ui.loseXpText.text = $"+{actualXpChange} XP";
            if (ui.loseTrophyText != null) ui.loseTrophyText.text = $"-{actualTrophyChange}";
        }

        if (ui.matchVoiceController != null)
        {
            string sessionId = session.ClientFlexData["MatchInfo"]["ChatRoomId"].asString;

            if (!string.IsNullOrEmpty(sessionId))
            {
                ui.matchVoiceController.gameObject.SetActive(true);
                ui.matchVoiceController.SetupMatchVoice(sessionId);
            }
        }
    }

    private void SetAvatarsAndNames(UnityEngine.UI.Image[] winAvs, UnityEngine.UI.Image[] loseAvs, TMPro.TextMeshProUGUI[] winNames, TMPro.TextMeshProUGUI[] loseNames, int w1, int w2, int l1, int l2)
    {
        if (winAvs != null && winAvs.Length >= 2) { winAvs[0].sprite = ui.GetPlayerAvatarSprite(w1); winAvs[1].sprite = ui.GetPlayerAvatarSprite(w2); }
        if (loseAvs != null && loseAvs.Length >= 2) { loseAvs[0].sprite = ui.GetPlayerAvatarSprite(l1); loseAvs[1].sprite = ui.GetPlayerAvatarSprite(l2); }
        if (winNames != null && winNames.Length >= 2) { winNames[0].text = ui.GetPlayerNickname(w1); winNames[1].text = ui.GetPlayerNickname(w2); }
        if (loseNames != null && loseNames.Length >= 2) { loseNames[0].text = ui.GetPlayerNickname(l1); loseNames[1].text = ui.GetPlayerNickname(l2); }
    }

    private void OnBackToMenu()
    {
        if (isReturningToMenu) return;
        isReturningToMenu = true;

        if (Tetra.Voice.VoiceChatManager.Instance != null)
        {
            Tetra.Voice.VoiceChatManager.Instance.Disconnect();
        }

        bool didIWin = ui.winPanel != null && ui.winPanel.activeSelf;

        RewardTransitionData.HasPendingRewards = true;
        RewardTransitionData.IsWin = didIWin;
        RewardTransitionData.Coins = actualCoinChange;
        RewardTransitionData.XP = actualXpChange;
        RewardTransitionData.Trophies = actualTrophyChange;

        UnityEngine.SceneManagement.SceneManager.LoadScene(ui.mainMenuSceneName);
    }
}