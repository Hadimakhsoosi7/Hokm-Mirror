using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Hokm;
using System.Collections;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System;

public class HokmUIManager : MonoBehaviour
{
    [Header("Session Object")]
    [SerializeField] private HokmGameSession session;

    [Header("Card System")]
    [SerializeField] private CardSpriteData cardSpriteData;
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private CardDealAnimator dealAnimator;

    [Header("Player Info")]
    [SerializeField] private TextMeshProUGUI[] playerNameTexts;
    [SerializeField] private Image[] playerAvatarImages;
    [SerializeField] private AvatarDatabase avatarDatabase;

    [Header("Game Info")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI phaseText;
    [SerializeField] private TextMeshProUGUI trickInfoText;

    [Header("Hand Scores")]
    [SerializeField] private TextMeshProUGUI myTeamHandScoreText;
    [SerializeField] private TextMeshProUGUI opponentTeamHandScoreText;

    [Header("Trick Indicators")]
    [SerializeField] private GameObject[] myTeamTrickDots;
    [SerializeField] private GameObject[] opponentTeamTrickDots;

    [Header("Trump Selection Panel")]
    [SerializeField] private GameObject trumpSelectionPanel;
    [SerializeField] private Button btnClubs;
    [SerializeField] private Button btnDiamonds;
    [SerializeField] private Button btnHearts;
    [SerializeField] private Button btnSpades;

    [Header("Trump Selection Extras")]
    [SerializeField] private GameObject waitingForHakemPanel;
    [SerializeField] private TextMeshProUGUI waitingHakemNameText;

    // --- تنظیمات جدید برای تایمر تعیین حکم ---
    [Header("Trump Timer")]
    [SerializeField] private Image trumpTimerFillImage; // عکس تایمر (باید روی Filled تنظیم شود)
    [SerializeField] private TextMeshProUGUI trumpTimerText; // (اختیاری) متن ثانیه شمار
    [SerializeField] private float trumpSelectionTime = 15f; // کل زمان انتخاب حکم (مثلاً 15 ثانیه)
    private Coroutine trumpTimerCoroutine;

    // --- ارجاع به کلاس جدیدِ انیمیشن ---
    [Header("Trump Animator")]
    [SerializeField] private TrumpAnimatorController trumpAnimatorController;

    [Header("Match Over Panels")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private GameObject losePanel;
    [SerializeField] private Button[] backToMenuButtons;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Win Panel Avatars")]
    [SerializeField] private Image[] winPanelWinnerAvatars;
    [SerializeField] private Image[] winPanelLoserAvatars;

    [Header("Win Panel Names")]
    [SerializeField] private TextMeshProUGUI[] winPanelWinnerNames;
    [SerializeField] private TextMeshProUGUI[] winPanelLoserNames;

    [Header("Win Panel Rewards")]
    [SerializeField] private TextMeshProUGUI winCoinsText;
    [SerializeField] private TextMeshProUGUI winXpText;
    [SerializeField] private TextMeshProUGUI winTrophyText;

    [Header("Win Panel Scores (NEW)")]
    [SerializeField] private TextMeshProUGUI winPanelWinnerScoreText;
    [SerializeField] private TextMeshProUGUI winPanelLoserScoreText;

    [Header("Lose Panel Avatars")]
    [SerializeField] private Image[] losePanelWinnerAvatars;
    [SerializeField] private Image[] losePanelLoserAvatars;

    [Header("Lose Panel Names")]
    [SerializeField] private TextMeshProUGUI[] losePanelWinnerNames;
    [SerializeField] private TextMeshProUGUI[] losePanelLoserNames;

    [Header("Lose Panel Rewards")]
    [SerializeField] private TextMeshProUGUI loseXpText;
    [SerializeField] private TextMeshProUGUI loseTrophyText;

    [Header("Lose Panel Scores (NEW)")]
    [SerializeField] private TextMeshProUGUI losePanelWinnerScoreText;
    [SerializeField] private TextMeshProUGUI losePanelLoserScoreText;

    [Header("Hakem Indicators")]
    [SerializeField] private GameObject[] hakemIndicators;

    [Header("Timer")]
    [SerializeField] private TurnTimerUI turnTimerUI;

    private int ToSeatIndex(int playerIndex)
    {
        return (playerIndex - session.MyPlayerIndex + 4) % 4;
    }

    private int ToPlayerIndex(int seatIndex)
    {
        return (seatIndex + session.MyPlayerIndex) % 4;
    }

    private void Start()
    {
        if (session == null)
        {
            Debug.LogError("[HokmUI] HokmGameSession reference is missing!");
            return;
        }

        SubscribeToEvents();
        SetupButtons();

        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);

        StartCoroutine(WaitAndInitialize());
    }

    private IEnumerator WaitAndInitialize()
    {
        while (session.MyPlayerIndex < 0)
        {
            yield return null;
        }

        Debug.Log($"[HokmUI] MyPlayerIndex = {session.MyPlayerIndex}");

        if (dealAnimator != null)
            dealAnimator.Initialize(session.MyPlayerIndex);
    }

    private void OnDestroy()
    {
        if (dealAnimator != null)
            dealAnimator.OnLocalCardPlayed -= OnLocalCardPlayed;

        UnsubscribeFromEvents();
    }

    private void SubscribeToEvents()
    {
        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnCardsDealt += HandleCardsDealt;
        session.OnTurnChanged += HandleTurnChanged;
        session.OnCardPlayed += HandleCardPlayed;
        session.OnTrickWon += HandleTrickWon;
        session.OnRoundOver += HandleRoundOver;
        session.OnHakemMustChooseTrump += HandleHakemMustChooseTrump;
        session.OnTrumpChosen += HandleTrumpChosen;
        session.OnRoundScored += HandleRoundScored;
        session.OnMatchOver += HandleMatchOver;
        session.OnDealClearAll += HandleDealClearAll;
        session.OnDealBatch += HandleDealBatch;
        session.OnDealAllDone += HandleDealAllDone;
    }

    private void UnsubscribeFromEvents()
    {
        if (session == null) return;
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnCardsDealt -= HandleCardsDealt;
        session.OnTurnChanged -= HandleTurnChanged;
        session.OnCardPlayed -= HandleCardPlayed;
        session.OnTrickWon -= HandleTrickWon;
        session.OnRoundOver -= HandleRoundOver;
        session.OnHakemMustChooseTrump -= HandleHakemMustChooseTrump;
        session.OnTrumpChosen -= HandleTrumpChosen;
        session.OnRoundScored -= HandleRoundScored;
        session.OnMatchOver -= HandleMatchOver;
        session.OnDealClearAll -= HandleDealClearAll;
        session.OnDealBatch -= HandleDealBatch;
        session.OnDealAllDone -= HandleDealAllDone;
    }

    private void SetupButtons()
    {
        if (btnClubs != null) btnClubs.onClick.AddListener(() => OnTrumpClicked(Suit.Clubs));
        if (btnDiamonds != null) btnDiamonds.onClick.AddListener(() => OnTrumpClicked(Suit.Diamonds));
        if (btnHearts != null) btnHearts.onClick.AddListener(() => OnTrumpClicked(Suit.Hearts));
        if (btnSpades != null) btnSpades.onClick.AddListener(() => OnTrumpClicked(Suit.Spades));

        if (backToMenuButtons != null)
        {
            foreach (var btn in backToMenuButtons)
            {
                if (btn != null) btn.onClick.AddListener(OnBackToMenu);
            }
        }

        if (playerAvatarImages != null)
        {
            for (int i = 0; i < playerAvatarImages.Length; i++)
            {
                if (playerAvatarImages[i] != null)
                {
                    Button btn = playerAvatarImages[i].GetComponent<Button>();
                    if (btn == null) btn = playerAvatarImages[i].gameObject.AddComponent<Button>();

                    int seatIndex = i;
                    btn.onClick.AddListener(() => OnAvatarClicked(seatIndex));
                }
            }
        }
    }

    private void OnAvatarClicked(int seatIndex)
    {
        if (session == null || session.Members == null) return;

        int playerIndex = ToPlayerIndex(seatIndex);

        if (playerIndex >= 0 && playerIndex < session.Members.Count)
        {
            var member = session.Members[playerIndex];
            if (member == null) return;

            bool isSelf = (playerIndex == session.MyPlayerIndex);

            if (isSelf) return;

            if (ProfilePanelUI.Instance != null)
            {
                string accountId = member.AccountId;
                string nickname = member.Nickname ?? "کاربر ناشناس";
                FlexData avatarData = member.Avatar;

                int level = 1;
                int trophy = 0;

                if (avatarData != null)
                {
                    try
                    {
                        int xp = avatarData["Stats"]["XP"].asIntDef(0);
                        if (xp > 0)
                        {
                            level = ProgressManager.GetLevelFromTotalXP(xp);
                        }
                        trophy = avatarData["Stats"]["Trophy"].asIntDef(0);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[HokmUI] Could not extract stats for profile: {e.Message}");
                    }
                }

                var friendState = ProfilePanelUI.GetFriendState(accountId);
                ProfilePanelUI.Instance.ShowLeaderboardProfile(accountId, nickname, avatarData, friendState, level, trophy);
            }
        }
    }

    private void HandleDealClearAll()
    {
        if (dealAnimator != null)
        {
            dealAnimator.OnLocalCardPlayed -= OnLocalCardPlayed;
            dealAnimator.ClearAll();
        }
        ClearTable();
    }

    private void HandleDealBatch(int playerIndex, List<Card> cards, bool faceUp)
    {
        if (dealAnimator != null)
            StartCoroutine(dealAnimator.DealCardsToPlayer(playerIndex, cards, faceUp));
    }

    private void HandleDealAllDone()
    {
        if (dealAnimator != null)
            dealAnimator.OnLocalCardPlayed += OnLocalCardPlayed;
        UpdateScore();

        StartCoroutine(ReorderAfterDelay());
    }

    private IEnumerator ReorderAfterDelay()
    {
        yield return new WaitForSeconds(0.6f);

        if (dealAnimator != null && session.Players != null)
        {
            for (int i = 0; i < 4; i++)
            {
                dealAnimator.ReorderHand(i, new List<Card>(session.Players[i].Hand));
            }
        }

        RefreshPlayableHighlights();
    }

    private void OnLocalCardPlayed(Card card)
    {
        session.RequestPlayCard(card.Id);
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phaseText != null) phaseText.text = $"Phase: {phase}";
    }

    private void HandleHakemMustChooseTrump(int hakemIdx, List<Card> firstFive)
    {
        bool iAmHakem = (session.MyPlayerIndex == hakemIdx);

        if (iAmHakem)
        {
            if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(true);
            if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);

            // شروع تایمر انتخاب حکم
            StartTrumpTimer();
        }
        else
        {
            if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
            if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(true);

            if (waitingHakemNameText != null)
            {
                string hakemName = GetPlayerNickname(hakemIdx);
                waitingHakemNameText.text = $"{hakemName} در حال انتخاب حکم است...";
            }
        }

        for (int playerIdx = 0; playerIdx < 4; playerIdx++)
        {
            int seat = ToSeatIndex(playerIdx);
            string name = GetPlayerNickname(playerIdx);

            if (playerNameTexts != null && seat < playerNameTexts.Length && playerNameTexts[seat] != null)
                playerNameTexts[seat].text = name;

            if (hakemIndicators != null && seat < hakemIndicators.Length && hakemIndicators[seat] != null)
                hakemIndicators[seat].SetActive(playerIdx == hakemIdx);

            if (playerAvatarImages != null && seat < playerAvatarImages.Length && playerAvatarImages[seat] != null
                && session.Members != null && playerIdx < session.Members.Count)
            {
                playerAvatarImages[seat].sprite = GetAvatarSprite(session.Members[playerIdx].Avatar);
                playerAvatarImages[seat].gameObject.SetActive(true);
            }
        }
    }

    // --- متدهای مربوط به مدیریت تایمر ---
    private void StartTrumpTimer()
    {
        StopTrumpTimer(); // اگر تایمر قبلی روشن بود اول آن را خاموش می‌کنیم
        trumpTimerCoroutine = StartCoroutine(TrumpTimerRoutine());
    }

    private void StopTrumpTimer()
    {
        if (trumpTimerCoroutine != null)
        {
            StopCoroutine(trumpTimerCoroutine);
            trumpTimerCoroutine = null;
        }
    }

    private IEnumerator TrumpTimerRoutine()
    {
        float timer = trumpSelectionTime;

        while (timer > 0)
        {
            timer -= Time.deltaTime; // کم کردن زمان به صورت فریم به فریم

            // پر و خالی شدن نرمِ تصویر تایمر
            if (trumpTimerFillImage != null)
            {
                trumpTimerFillImage.fillAmount = timer / trumpSelectionTime;
            }

            // نمایش عدد ثانیه شمار
            if (trumpTimerText != null)
            {
                trumpTimerText.text = Mathf.CeilToInt(timer).ToString();
            }

            yield return null;
        }

        // وقتی زمان تمام شد صفر را نشان بده
        if (trumpTimerFillImage != null) trumpTimerFillImage.fillAmount = 0;
        if (trumpTimerText != null) trumpTimerText.text = "0";

        // (اختیاری) اگر سرور خودکار حکم را در زمان پایان تایمر انتخاب نمی‌کند، می‌توانید اینجا یک منطق رندوم بنویسید.
    }

    private void HandleTrumpChosen(Suit suit)
    {
        // بستن پنل‌ها و متوقف کردن تایمر
        StopTrumpTimer();

        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);

        // اجرا کردن انیمیشن از طریق کلاس مستقل
        if (trumpAnimatorController != null && cardSpriteData != null)
        {
            Sprite trumpSprite = GetTrumpSprite(suit);
            trumpAnimatorController.PlayTrumpAnimation(trumpSprite);
        }
    }

    private Sprite GetTrumpSprite(Suit suit)
    {
        return suit switch
        {
            Suit.Clubs => cardSpriteData.clubsTrumpSprite,
            Suit.Diamonds => cardSpriteData.diamondsTrumpSprite,
            Suit.Hearts => cardSpriteData.heartsTrumpSprite,
            Suit.Spades => cardSpriteData.spadesTrumpSprite,
            _ => null
        };
    }

    private void HandleCardsDealt()
    {
        UpdateScore();
    }

    private void HandleTurnChanged(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        RefreshPlayableHighlights();

        if (turnTimerUI != null)
            turnTimerUI.SetCurrentPlayer(seat);

        if (trickInfoText != null)
        {
            string[] seatNames = { "South (You)", "East", "North", "West" };
            trickInfoText.text = $"Trick {session.TrickNumber + 1}/13 | Turn: {seatNames[seat]}";
        }
    }

    private void HandleCardPlayed(int playerIndex, Card card)
    {
        bool isLocal = (playerIndex == session.MyPlayerIndex);

        if (dealAnimator != null)
        {
            if (!isLocal)
            {
                dealAnimator.PlayRemoteCard(playerIndex, card, true);
            }
            else
            {
                dealAnimator.ForcePlayLocalCardVisual(card);
            }
        }

        RefreshPlayableHighlights();
    }

    private void HandleTrickWon(int winnerIndex, int t0, int t1)
    {
        UpdateScore();
        UpdateTrickDots();
        if (dealAnimator != null)
            dealAnimator.ClearTableCards(1.0f);
        Invoke(nameof(ClearTable), 1.5f);
    }

    private void HandleRoundOver(int winningTeam)
    {
        UpdateScore();
    }

    private void HandleRoundScored(int winTeam, int points, int totalScore)
    {
        UpdateScore();
        UpdateHandScores();
    }

    private void HandleMatchOver(int winningTeam)
    {
        if (session == null) return;

        int myTeam = session.MyPlayerIndex % 2;
        bool didIWin = (myTeam == winningTeam);

        if (winPanel != null) winPanel.SetActive(didIWin);
        if (losePanel != null) losePanel.SetActive(!didIWin);

        int winner1 = winningTeam;
        int winner2 = winningTeam + 2;
        int loser1 = (1 - winningTeam);
        int loser2 = (1 - winningTeam) + 2;

        int winningScore = (winningTeam == 0) ? session.Team0MatchScore : session.Team1MatchScore;
        int losingScore = (winningTeam == 0) ? session.Team1MatchScore : session.Team0MatchScore;

        Sprite w1Sprite = GetPlayerAvatarSprite(winner1);
        Sprite w2Sprite = GetPlayerAvatarSprite(winner2);
        Sprite l1Sprite = GetPlayerAvatarSprite(loser1);
        Sprite l2Sprite = GetPlayerAvatarSprite(loser2);

        string w1Name = GetPlayerNickname(winner1);
        string w2Name = GetPlayerNickname(winner2);
        string l1Name = GetPlayerNickname(loser1);
        string l2Name = GetPlayerNickname(loser2);

        if (didIWin)
        {
            if (winPanelWinnerAvatars != null && winPanelWinnerAvatars.Length >= 2)
            {
                winPanelWinnerAvatars[0].sprite = w1Sprite;
                winPanelWinnerAvatars[1].sprite = w2Sprite;
            }
            if (winPanelLoserAvatars != null && winPanelLoserAvatars.Length >= 2)
            {
                winPanelLoserAvatars[0].sprite = l1Sprite;
                winPanelLoserAvatars[1].sprite = l2Sprite;
            }

            if (winPanelWinnerNames != null && winPanelWinnerNames.Length >= 2)
            {
                winPanelWinnerNames[0].text = w1Name;
                winPanelWinnerNames[1].text = w2Name;
            }
            if (winPanelLoserNames != null && winPanelLoserNames.Length >= 2)
            {
                winPanelLoserNames[0].text = l1Name;
                winPanelLoserNames[1].text = l2Name;
            }

            if (winPanelWinnerScoreText != null) winPanelWinnerScoreText.text = winningScore.ToString();
            if (winPanelLoserScoreText != null) winPanelLoserScoreText.text = losingScore.ToString();

            if (MatchmakingManager.CurrentMode != null)
            {
                if (winCoinsText != null)
                    winCoinsText.text = $"+{MatchmakingManager.CurrentMode.rewardAmount}";

                if (winXpText != null)
                    winXpText.text = $"+{MatchmakingManager.CurrentMode.xpReward} XP";

                if (winTrophyText != null)
                    winTrophyText.text = $"+{MatchmakingManager.CurrentMode.winTrophy}";
            }
        }
        else
        {
            if (losePanelWinnerAvatars != null && losePanelWinnerAvatars.Length >= 2)
            {
                losePanelWinnerAvatars[0].sprite = w1Sprite;
                losePanelWinnerAvatars[1].sprite = w2Sprite;
            }
            if (losePanelLoserAvatars != null && losePanelLoserAvatars.Length >= 2)
            {
                losePanelLoserAvatars[0].sprite = l1Sprite;
                losePanelLoserAvatars[1].sprite = l2Sprite;
            }

            if (losePanelWinnerNames != null && losePanelWinnerNames.Length >= 2)
            {
                losePanelWinnerNames[0].text = w1Name;
                losePanelWinnerNames[1].text = w2Name;
            }
            if (losePanelLoserNames != null && losePanelLoserNames.Length >= 2)
            {
                losePanelLoserNames[0].text = l1Name;
                losePanelLoserNames[1].text = l2Name;
            }

            if (losePanelWinnerScoreText != null) losePanelWinnerScoreText.text = winningScore.ToString();
            if (losePanelLoserScoreText != null) losePanelLoserScoreText.text = losingScore.ToString();

            if (MatchmakingManager.CurrentMode != null)
            {
                if (loseXpText != null)
                    loseXpText.text = $"+{MatchmakingManager.CurrentMode.xpReward} XP";

                if (loseTrophyText != null)
                    loseTrophyText.text = $"-{MatchmakingManager.CurrentMode.loseTrophyPenalty}";
            }
        }
    }

    private void OnBackToMenu()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuSceneName);
    }

    private void OnTrumpClicked(Suit suit) => session.RequestChooseTrump((int)suit);

    private void RefreshPlayableHighlights()
    {
        if (session == null || session.CurrentPhase != GamePhase.Playing) return;

        int myIdx = session.MyPlayerIndex;
        if (dealAnimator == null) return;

        List<Card> playable = (myIdx == session.CurrentTurnIndex)
            ? session.GetPlayableCardsForPlayer(myIdx)
            : new List<Card>();

        bool isMyTurn = (myIdx == session.CurrentTurnIndex);
        dealAnimator.UpdatePlayableState(myIdx, playable, isMyTurn);
    }

    private void ClearTable()
    {
    }

    private void UpdateScore()
    {
        if (scoreText != null && session != null)
            scoreText.text = $"T0: {session.Team0Tricks} | T1: {session.Team1Tricks}  " +
                $"[Match: {session.Team0MatchScore}-{session.Team1MatchScore}]";

        UpdateTrickDots();
    }

    private void UpdateHandScores()
    {
        if (session == null) return;

        int myTeam = session.MyPlayerIndex % 2;

        if (myTeam == 0)
        {
            if (myTeamHandScoreText != null) myTeamHandScoreText.text = session.Team0MatchScore.ToString();
            if (opponentTeamHandScoreText != null) opponentTeamHandScoreText.text = session.Team1MatchScore.ToString();
        }
        else
        {
            if (myTeamHandScoreText != null) myTeamHandScoreText.text = session.Team1MatchScore.ToString();
            if (opponentTeamHandScoreText != null) opponentTeamHandScoreText.text = session.Team0MatchScore.ToString();
        }
    }

    private void UpdateTrickDots()
    {
        if (session == null) return;

        int myTeam = session.MyPlayerIndex % 2;
        int myTeamTricks = (myTeam == 0) ? session.Team0Tricks : session.Team1Tricks;
        int opponentTeamTricks = (myTeam == 0) ? session.Team1Tricks : session.Team0Tricks;

        for (int i = 0; i < 7; i++)
        {
            if (myTeamTrickDots != null && i < myTeamTrickDots.Length && myTeamTrickDots[i] != null)
                myTeamTrickDots[i].SetActive(i < myTeamTricks);

            if (opponentTeamTrickDots != null && i < opponentTeamTrickDots.Length && opponentTeamTrickDots[i] != null)
                opponentTeamTrickDots[i].SetActive(i < opponentTeamTricks);
        }
    }

    private string GetPlayerNickname(int playerIndex)
    {
        if (session.Members != null && playerIndex < session.Members.Count)
        {
            return session.Members[playerIndex].Nickname ?? $"P{playerIndex}";
        }
        return (session.Players != null && playerIndex < session.Players.Length)
            ? session.Players[playerIndex].DisplayName : $"P{playerIndex}";
    }

    private Sprite GetAvatarSprite(FlexData avatarData)
    {
        if (avatarData == null || avatarDatabase == null) return null;

        string avatarKey = avatarData["Appearance"]["Selected"].asString;

        if (string.IsNullOrEmpty(avatarKey))
        {
            avatarKey = "Avatar01";
        }

        return avatarDatabase.GetSprite(avatarKey);
    }

    private Sprite GetPlayerAvatarSprite(int playerIndex)
    {
        if (session.Members != null && playerIndex < session.Members.Count)
        {
            return GetAvatarSprite(session.Members[playerIndex].Avatar);
        }
        return null;
    }
}