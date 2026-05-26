using Hokm;
using System;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
    [SerializeField] private Button[] playerProfileButtons;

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

    [Header("Your Turn Indicator")]
    [SerializeField] private CanvasGroup yourTurnCanvasGroup;

    [Header("Trump Selection Panel")]
    [SerializeField] private GameObject trumpSelectionPanel;
    [SerializeField] private Button btnClubs;
    [SerializeField] private Button btnDiamonds;
    [SerializeField] private Button btnHearts;
    [SerializeField] private Button btnSpades;

    [Header("Trump Selection Extras")]
    [SerializeField] private GameObject waitingForHakemPanel;
    [SerializeField] private TextMeshProUGUI waitingHakemNameText;

    [Header("Crown Animation Center")]
    [SerializeField] private Animator crownAnimator;
    [SerializeField] private GameObject centerCrownObject;

    [Header("Trump Timer")]
    [SerializeField] private Image trumpTimerFillImage;
    [SerializeField] private TextMeshProUGUI trumpTimerText;
    [SerializeField] private float trumpSelectionTime = 15f;
    private Coroutine trumpTimerCoroutine;

    [Header("Trump Animator")]
    [SerializeField] private TrumpAnimatorController trumpAnimatorController;
    [SerializeField] private float delayBeforeTrumpAnimation = 0.3f;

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

    [Header("Timer")]
    [SerializeField] private TurnTimerUI turnTimerUI;

    [Header("Quick Chat In-Game")]
    [SerializeField] private QuickChatDatabase chatDatabase;
    [SerializeField] private ChatBubbleUI[] chatBubbles;

    [Header("Give Up System")]
    [SerializeField] private Button btnGiveUp;
    [SerializeField] private GameObject giveUpConfirmPanel;
    [SerializeField] private Button btnConfirmGiveUp;
    [SerializeField] private Button btnCancelGiveUp;

    [Header("Network Status UI")]
    [SerializeField] private GameObject reconnectingPanel;
    
    private bool isReturningToMenu = false;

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
        if (giveUpConfirmPanel != null) giveUpConfirmPanel.SetActive(false);

        StartCoroutine(WaitAndInitialize());

        TetraServer.OnDisconnect += HandleDisconnect;
        TetraServer.OnConnectToServer += HandleReconnect;

        // مخفی کردن پنل در شروع
        if (reconnectingPanel != null) reconnectingPanel.SetActive(false);
    }

    private void HandleDisconnect(Tetra.Core.DisconnectReason reason)
    {
        // وقتی نت قطع میشه، پنل رو نشون بده تا کاربر نفهمیده "بات" داره جاش بازی می‌کنه!
        if (reconnectingPanel != null) reconnectingPanel.SetActive(true);
        Debug.Log("[HokmUI] Connection lost, showing reconnect panel.");
    }

    private void HandleReconnect()
    {
        // وقتی وصل شدیم، پنل رو ببند
        if (reconnectingPanel != null) reconnectingPanel.SetActive(false);
        Debug.Log("[HokmUI] Reconnected! Hiding panel.");
    }

    private IEnumerator WaitAndInitialize()
    {
        while (session.MyPlayerIndex < 0)
        {
            yield return null;
        }

        if (dealAnimator != null)
            dealAnimator.Initialize(session.MyPlayerIndex);
    }

    private void OnDestroy()
    {
        if (dealAnimator != null)
            dealAnimator.OnLocalCardPlayed -= OnLocalCardPlayed;

        UnsubscribeFromEvents();

        TetraServer.OnDisconnect -= HandleDisconnect;
        TetraServer.OnConnectToServer -= HandleReconnect;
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
        session.OnQuickChatReceived += HandleQuickChatReceived;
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
        session.OnQuickChatReceived -= HandleQuickChatReceived;
    }

    private void SetupButtons()
    {
        if (btnClubs != null) btnClubs.onClick.AddListener(() => OnTrumpClicked(Suit.Clubs));
        if (btnDiamonds != null) btnDiamonds.onClick.AddListener(() => OnTrumpClicked(Suit.Diamonds));
        if (btnHearts != null) btnHearts.onClick.AddListener(() => OnTrumpClicked(Suit.Hearts));
        if (btnSpades != null) btnSpades.onClick.AddListener(() => OnTrumpClicked(Suit.Spades));
        if (btnGiveUp != null)
            btnGiveUp.onClick.AddListener(() => { if (giveUpConfirmPanel != null) giveUpConfirmPanel.SetActive(true); });

        if (btnCancelGiveUp != null)
            btnCancelGiveUp.onClick.AddListener(() => { if (giveUpConfirmPanel != null) giveUpConfirmPanel.SetActive(false); });

        if (btnConfirmGiveUp != null)
            btnConfirmGiveUp.onClick.AddListener(OnGiveUpConfirmed);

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

        if (playerProfileButtons != null)
        {
            for (int i = 0; i < playerProfileButtons.Length; i++)
            {
                if (playerProfileButtons[i] != null)
                {
                    int seatIndex = i;
                    playerProfileButtons[i].onClick.AddListener(() => OnAvatarClicked(seatIndex));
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

                // به جای گرفتن از member، مقدار رو کاملاً خالی می‌فرستیم تا بدون ارور رد بشه
                string uniqueId = "";

                string nickname = member.Nickname ?? "Unknown";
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

                // ارسال به پروفایل با uniqueId خالی
                ProfilePanelUI.Instance.ShowLeaderboardProfile(accountId, uniqueId, nickname, avatarData, friendState, level, trophy);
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
        HideYourTurnMessage();
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phaseText != null) phaseText.text = $"Phase: {phase}";
    }

    private void HandleHakemMustChooseTrump(int hakemIdx, List<Card> firstFive)
    {
        StartCoroutine(HakemSelectionRoutine(hakemIdx));
    }

    private IEnumerator HakemSelectionRoutine(int hakemIdx)
    {
        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);

        for (int playerIdx = 0; playerIdx < 4; playerIdx++)
        {
            int seat = ToSeatIndex(playerIdx);
            string name = GetPlayerNickname(playerIdx);

            if (playerNameTexts != null && seat < playerNameTexts.Length && playerNameTexts[seat] != null)
                playerNameTexts[seat].text = name;

            if (playerAvatarImages != null && seat < playerAvatarImages.Length && playerAvatarImages[seat] != null
                && session.Members != null && playerIdx < session.Members.Count)
            {
                playerAvatarImages[seat].sprite = GetAvatarSprite(session.Members[playerIdx].Avatar);
                playerAvatarImages[seat].gameObject.SetActive(true);
            }
        }

        int hakemSeatIndex = ToSeatIndex(hakemIdx);
        PlayCrownAnimation(hakemSeatIndex);

        yield return new WaitForSeconds(1.2f);

        bool iAmHakem = (session.MyPlayerIndex == hakemIdx);

        if (iAmHakem)
        {
            if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(true);
            StartTrumpTimer();
        }
        else
        {
            if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(true);

            if (waitingHakemNameText != null)
            {
                string hakemName = GetPlayerNickname(hakemIdx);
                waitingHakemNameText.text = hakemName;
            }
        }
    }

    private void PlayCrownAnimation(int seatIndex)
    {
        if (crownAnimator == null || centerCrownObject == null) return;

        centerCrownObject.SetActive(true);
        crownAnimator.enabled = true;

        switch (seatIndex)
        {
            case 0:
                crownAnimator.Play("CrownToMyPanelHakem", -1, 0f);
                break;
            case 1:
                crownAnimator.Play("CrownToHakemRight", -1, 0f);
                break;
            case 2:
                crownAnimator.Play("CrownToHakemTeammate", -1, 0f);
                break;
            case 3:
                crownAnimator.Play("CrownToHakemLeft", -1, 0f);
                break;
        }
    }

    private void StartTrumpTimer()
    {
        StopTrumpTimer();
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
            timer -= Time.deltaTime;

            if (trumpTimerFillImage != null)
            {
                trumpTimerFillImage.fillAmount = timer / trumpSelectionTime;
            }

            if (trumpTimerText != null)
            {
                trumpTimerText.text = Mathf.CeilToInt(timer).ToString();
            }

            yield return null;
        }

        if (trumpTimerFillImage != null) trumpTimerFillImage.fillAmount = 0;
        if (trumpTimerText != null) trumpTimerText.text = "0";
    }

    private void HandleTrumpChosen(Suit suit)
    {
        StopTrumpTimer();
        StartCoroutine(TrumpChosenRoutine(suit));
    }

    private IEnumerator TrumpChosenRoutine(Suit suit)
    {
        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);

        yield return new WaitForSeconds(delayBeforeTrumpAnimation);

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

        if (playerIndex == session.MyPlayerIndex)
        {
            ShowYourTurnMessage();
        }
        else
        {
            HideYourTurnMessage();
        }
    }

    private void ShowYourTurnMessage()
    {
        if (yourTurnCanvasGroup == null) return;

        LeanTween.cancel(yourTurnCanvasGroup.gameObject);

        yourTurnCanvasGroup.gameObject.SetActive(true);
        yourTurnCanvasGroup.alpha = 0f;

        RectTransform rect = yourTurnCanvasGroup.GetComponent<RectTransform>();
        rect.localScale = Vector3.one * 0.9f;

        LeanTween.alphaCanvas(yourTurnCanvasGroup, 1f, 0.4f).setEase(LeanTweenType.easeOutQuint);
        LeanTween.scale(rect, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutQuint);
    }

    private void HideYourTurnMessage()
    {
        if (yourTurnCanvasGroup == null || !yourTurnCanvasGroup.gameObject.activeSelf) return;

        LeanTween.cancel(yourTurnCanvasGroup.gameObject);

        LeanTween.alphaCanvas(yourTurnCanvasGroup, 0f, 0.15f)
            .setEase(LeanTweenType.easeOutQuint)
            .setOnComplete(() =>
            {
                yourTurnCanvasGroup.gameObject.SetActive(false);
            });
    }

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        bool isLocal = (playerIndex == session.MyPlayerIndex);

        if (dealAnimator != null)
        {
            if (!isLocal)
            {
                // حریف بازی کرده، کارت رو همراه با انیمیشن میندازیم رو میز
                dealAnimator.PlayRemoteCard(playerIndex, card, true, cutLevel);
            }
            else
            {
                // خودمون بازی کردیم
                dealAnimator.ForcePlayLocalCardVisual(card);

                // افکت دوربین و لرزش رو هم برای خودمون فراخوانی می‌کنیم
                dealAnimator.ApplyLocalCutImpact(card, cutLevel);
            }
        }

        RefreshPlayableHighlights();
    }

    private void HandleTrickWon(int winnerIndex, int t0, int t1)
    {
        if (scoreText != null && session != null)
            scoreText.text = $"T0: {t0} | T1: {t1}  " +
                $"[Match: {session.Team0MatchScore}-{session.Team1MatchScore}]";

        int myTeam = session.MyPlayerIndex % 2;
        int winnerTeam = winnerIndex % 2;

        int myTeamTricks = (myTeam == 0) ? t0 : t1;
        int opponentTeamTricks = (myTeam == 0) ? t1 : t0;

        GameObject targetTrickDot = null;

        if (winnerTeam == myTeam)
        {
            if (myTeamTricks > 0 && myTeamTrickDots != null && myTeamTrickDots.Length >= myTeamTricks)
                targetTrickDot = myTeamTrickDots[myTeamTricks - 1];
        }
        else
        {
            if (opponentTeamTricks > 0 && opponentTeamTrickDots != null && opponentTeamTrickDots.Length >= opponentTeamTricks)
                targetTrickDot = opponentTeamTrickDots[opponentTeamTricks - 1];
        }

        if (dealAnimator != null && targetTrickDot != null)
        {
            targetTrickDot.SetActive(true);
            CanvasGroup cg = targetTrickDot.GetComponent<CanvasGroup>();
            if (cg == null) cg = targetTrickDot.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            if (targetTrickDot.transform.parent != null)
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(targetTrickDot.transform.parent.GetComponent<RectTransform>());

            Vector3 targetWorldPosition = targetTrickDot.transform.position;

            dealAnimator.CollectCardsToPoint(targetWorldPosition, () =>
            {
                AnimateTrickDot(targetTrickDot);
                UpdateTrickDots();
            }, 1.0f);
        }
        else
        {
            UpdateTrickDots();
            if (dealAnimator != null) dealAnimator.ClearTableCards(1.0f);
        }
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
        if (isReturningToMenu) return;
        isReturningToMenu = true;

        bool didIWin = winPanel != null && winPanel.activeSelf;

        // ذخیره اطلاعات جوایز برای نمایش در منوی اصلی
        if (MatchmakingManager.CurrentMode != null)
        {
            RewardTransitionData.HasPendingRewards = true;
            RewardTransitionData.IsWin = didIWin;
            RewardTransitionData.Coins = didIWin ? MatchmakingManager.CurrentMode.rewardAmount : 0;
            RewardTransitionData.XP = MatchmakingManager.CurrentMode.xpReward;
            RewardTransitionData.Trophies = didIWin ? MatchmakingManager.CurrentMode.winTrophy : MatchmakingManager.CurrentMode.loseTrophyPenalty;
        }

        // لود کردن منوی اصلی بدون معطلی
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
    private void OnGiveUpConfirmed()
    {
        if (giveUpConfirmPanel != null) giveUpConfirmPanel.SetActive(false);

        if (session != null)
        {
            session.Giveup();
        }

        OnBackToMenu();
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
            // آپدیت نقطه‌های تیم خودمان
            if (myTeamTrickDots != null && i < myTeamTrickDots.Length && myTeamTrickDots[i] != null)
            {
                var dot = myTeamTrickDots[i];
                dot.SetActive(true);

                CanvasGroup cg = dot.GetComponent<CanvasGroup>();
                if (cg == null) cg = dot.AddComponent<CanvasGroup>();

                cg.alpha = (i < myTeamTricks) ? 1f : 0f;

                dot.transform.localScale = (i < myTeamTricks) ? Vector3.one : Vector3.one * 0.4f;
            }

            // آپدیت نقطه‌های تیم حریف
            if (opponentTeamTrickDots != null && i < opponentTeamTrickDots.Length && opponentTeamTrickDots[i] != null)
            {
                var dot = opponentTeamTrickDots[i];
                dot.SetActive(true);

                CanvasGroup cg = dot.GetComponent<CanvasGroup>();
                if (cg == null) cg = dot.AddComponent<CanvasGroup>();

                cg.alpha = (i < opponentTeamTricks) ? 1f : 0f;
                dot.transform.localScale = (i < opponentTeamTricks) ? Vector3.one : Vector3.one * 0.4f;
            }
        }
    }

    private void AnimateTrickDot(GameObject dotObject)
    {
        dotObject.SetActive(true);

        CanvasGroup cg = dotObject.GetComponent<CanvasGroup>();
        if (cg == null) cg = dotObject.AddComponent<CanvasGroup>();

        // شروع از کاملاً نامرئی و سایز صفر برای پاپ شدنِ قوی‌تر
        cg.alpha = 0f;
        dotObject.transform.localScale = Vector3.zero;

        // ظاهر شدن سریع با بانس مینیمال
        LeanTween.alphaCanvas(cg, 1f, 0.35f).setEase(LeanTweenType.easeOutBack);

        // بزرگ شدن تا سایز ۱ با یک اورشوت (بانس) تنظیم‌شده
        LeanTween.scale(dotObject, Vector3.one, 0.35f)
            .setEase(LeanTweenType.easeOutBack)
            .setOvershoot(1.5f); // این عدد میزان بانس رو تعیین می‌کنه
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

    private void HandleQuickChatReceived(int senderPlayerIndex, int messageId)
    {
        // تبدیل ایندکس سرور به ایندکس صندلی در گوشی شما
        int seatIndex = ToSeatIndex(senderPlayerIndex);

        if (chatDatabase != null && chatBubbles != null && seatIndex >= 0 && seatIndex < chatBubbles.Length)
        {
            if (chatBubbles[seatIndex] != null)
            {
                // خواندن متن پیام از روی دیتابیس بر اساس آیدی
                string msgText = chatDatabase.GetMessageText(messageId);

                // نمایش پیام در حباب چت همون صندلی
                chatBubbles[seatIndex].ShowMessage(msgText);

                // پخش صدای پاپام برای پیام جدید (اختیاری)
                // HokmAudioManager.Instance?.PlayChatPop();
            }
        }
    }
}