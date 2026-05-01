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
    [SerializeField] private Image trumpImage;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI phaseText;
    [SerializeField] private TextMeshProUGUI trickInfoText;

    [Header("Hand Scores")]
    [SerializeField] private TextMeshProUGUI team0HandScoreText;
    [SerializeField] private TextMeshProUGUI team1HandScoreText;

    [Header("Trick Indicators")]
    [SerializeField] private GameObject[] team0TrickDots;
    [SerializeField] private GameObject[] team1TrickDots;

    [Header("Trump Selection Panel")]
    [SerializeField] private GameObject trumpSelectionPanel;
    [SerializeField] private Button btnClubs;
    [SerializeField] private Button btnDiamonds;
    [SerializeField] private Button btnHearts;
    [SerializeField] private Button btnSpades;

    [Header("Match Over Panel")]
    [SerializeField] private GameObject matchOverPanel;
    [SerializeField] private TextMeshProUGUI matchOverText;
    [SerializeField] private Button backToMenuButton;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Hakem Indicators")]
    [SerializeField] private GameObject[] hakemIndicators;

    [Header("Timer")]
    [SerializeField] private TurnTimerUI turnTimerUI;

    private int ToSeatIndex(int playerIndex)
    {
        return (playerIndex - session.MyPlayerIndex + 4) % 4;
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
        if (matchOverPanel != null) matchOverPanel.SetActive(false);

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
        if (backToMenuButton != null) backToMenuButton.onClick.AddListener(OnBackToMenu);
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
        if (trumpSelectionPanel != null)
            trumpSelectionPanel.SetActive(iAmHakem);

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

    private void HandleTrumpChosen(Suit suit)
    {
        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (trumpImage != null && cardSpriteData != null)
        {
            trumpImage.sprite = GetTrumpSprite(suit);
            trumpImage.enabled = true;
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
        if (matchOverPanel != null)
        {
            matchOverPanel.SetActive(true);
            if (matchOverText != null)
                matchOverText.text = $"Team {winningTeam} Wins the Match!\n" +
                    $"Final: {session.Team0MatchScore} - {session.Team1MatchScore}";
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
        if (team0HandScoreText != null)
            team0HandScoreText.text = session.Team0MatchScore.ToString();
        if (team1HandScoreText != null)
            team1HandScoreText.text = session.Team1MatchScore.ToString();
    }

    private void UpdateTrickDots()
    {
        if (session == null) return;

        for (int i = 0; i < 7; i++)
        {
            if (team0TrickDots != null && i < team0TrickDots.Length && team0TrickDots[i] != null)
                team0TrickDots[i].SetActive(i < session.Team0Tricks);

            if (team1TrickDots != null && i < team1TrickDots.Length && team1TrickDots[i] != null)
                team1TrickDots[i].SetActive(i < session.Team1Tricks);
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

        try
        {
            var jObj = avatarData.ToJObject();
            if (jObj == null) return null;

            foreach (var prop in jObj.Properties())
            {
                if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
                {
                    return avatarDatabase.GetSprite(prop.Name);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[HokmUI] Avatar parse error: {e.Message}");
        }

        return null;
    }
}