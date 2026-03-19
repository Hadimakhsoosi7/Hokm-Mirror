using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Hokm;
using System.Collections;

public class HokmUIManager : MonoBehaviour
{
    [Header("Session Object")]
    [SerializeField] private HokmGameSession session;

    [Header("Card System")]
    [SerializeField] private CardSpriteData cardSpriteData;
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private CardDealAnimator dealAnimator;

    [Header("Player Hand Panels (4 panels)")]
    [SerializeField] private Transform[] playerHandContainers;

    [Header("Center Table")]
    [SerializeField] private Image[] tableCardImages;

    [Header("Player Info")]
    [SerializeField] private TextMeshProUGUI[] playerNameTexts;
    [SerializeField] private Image[] turnIndicators;

    [Header("Game Info")]
    [SerializeField] private TextMeshProUGUI trumpText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI phaseText;
    [SerializeField] private TextMeshProUGUI trickInfoText;

    [Header("Trump Selection Panel")]
    [SerializeField] private GameObject trumpSelectionPanel;
    [SerializeField] private Button btnClubs;
    [SerializeField] private Button btnDiamonds;
    [SerializeField] private Button btnHearts;
    [SerializeField] private Button btnSpades;

    [Header("Round Over Panel")]
    [SerializeField] private GameObject roundOverPanel;
    [SerializeField] private TextMeshProUGUI roundOverText;
    [SerializeField] private Button nextRoundButton;

    [Header("Match Over Panel")]
    [SerializeField] private GameObject matchOverPanel;
    [SerializeField] private TextMeshProUGUI matchOverText;

    [Header("Colors")]
    [SerializeField] private Color turnHighlight = Color.yellow;
    [SerializeField] private Color noTurnColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);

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
        if (roundOverPanel != null) roundOverPanel.SetActive(false);
        if (matchOverPanel != null) matchOverPanel.SetActive(false);

        // Initialize dealAnimator بعداً وقتی MyPlayerIndex آماده شد
        StartCoroutine(WaitAndInitialize());
    }

    private System.Collections.IEnumerator WaitAndInitialize()
    {
        // صبر کن تا MyPlayerIndex آماده بشه
        while (session.MyPlayerIndex < 0)
        {
            yield return null;
        }

        Debug.Log($"[HokmUI] ✅ MyPlayerIndex = {session.MyPlayerIndex}");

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

        if (nextRoundButton != null)
            nextRoundButton.onClick.AddListener(OnNextRoundClicked);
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
            if (playerNameTexts == null || seat >= playerNameTexts.Length || playerNameTexts[seat] == null)
                continue;

            string hakemBadge = (playerIdx == hakemIdx) ? " 👑HAKEM" : "";
            int team = playerIdx % 2;
            string name = (session.Players != null && playerIdx < session.Players.Length)
                ? session.Players[playerIdx].DisplayName : $"P{playerIdx}";

            playerNameTexts[seat].text = $"{name} (T{team}){hakemBadge}";
        }
    }

    private void HandleTrumpChosen(Suit suit)
    {
        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (trumpText != null) trumpText.text = $"Trump: {GetSuitEmoji(suit)}";
    }

    private void HandleCardsDealt()
    {
        UpdateScore();
    }

    private void HandleTurnChanged(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        for (int i = 0; i < 4; i++)
        {
            if (turnIndicators != null && i < turnIndicators.Length && turnIndicators[i] != null)
                turnIndicators[i].color = (i == seat) ? turnHighlight : noTurnColor;
        }
        RefreshPlayableHighlights();

        if (trickInfoText != null)
        {
            string[] seatNames = { "South (You)", "East", "North", "West" };
            trickInfoText.text = $"Trick {session.TrickNumber + 1}/13 | Turn: {seatNames[seat]}";
        }
    }

    private void HandleCardPlayed(int playerIndex, Card card)
    {
        int seat = ToSeatIndex(playerIndex);
        bool isLocal = (playerIndex == session.MyPlayerIndex);

        if (tableCardImages != null && seat < tableCardImages.Length && tableCardImages[seat] != null)
        {
            tableCardImages[seat].sprite = cardSpriteData.Get(card);
            tableCardImages[seat].gameObject.SetActive(true);
        }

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
        if (dealAnimator != null)
            dealAnimator.ClearTableCards(1.0f);
        Invoke(nameof(ClearTable), 1.5f);
    }

    private void HandleRoundOver(int winningTeam)
    {
        if (roundOverPanel != null)
        {
            roundOverPanel.SetActive(true);
            if (roundOverText != null)
                roundOverText.text = $"Team {winningTeam} Wins Round!\n" +
                    $"Tricks: {session.Team0Tricks} - {session.Team1Tricks}\n" +
                    $"Match: {session.Team0MatchScore} - {session.Team1MatchScore}";
        }
    }

    private void HandleRoundScored(int winTeam, int points, int totalScore)
    {
        UpdateScore();
    }

    private void HandleMatchOver(int winningTeam)
    {
        if (roundOverPanel != null) roundOverPanel.SetActive(false);

        if (matchOverPanel != null)
        {
            matchOverPanel.SetActive(true);
            if (matchOverText != null)
                matchOverText.text = $"Team {winningTeam} Wins the Match!\n" +
                    $"Final: {session.Team0MatchScore} - {session.Team1MatchScore}";
        }
    }

    private void OnTrumpClicked(Suit suit) => session.RequestChooseTrump((int)suit);

    private void OnNextRoundClicked()
    {
        if (roundOverPanel != null) roundOverPanel.SetActive(false);
    }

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
        if (tableCardImages == null) return;
        for (int i = 0; i < tableCardImages.Length; i++)
            if (tableCardImages[i] != null)
                tableCardImages[i].gameObject.SetActive(false);
    }

    private void UpdateScore()
    {
        if (scoreText != null && session != null)
            scoreText.text = $"T0: {session.Team0Tricks} | T1: {session.Team1Tricks}  " +
                $"[Match: {session.Team0MatchScore}-{session.Team1MatchScore}]";
    }

    private string GetSuitEmoji(Suit suit) => suit switch
    {
        Suit.Clubs => "♣",
        Suit.Diamonds => "♦",
        Suit.Hearts => "♥",
        Suit.Spades => "♠",
        _ => "?"
    };
}
