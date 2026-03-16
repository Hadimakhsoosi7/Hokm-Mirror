using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Hokm;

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

    private void Start()
    {
        if (session == null)
        {
            Debug.LogError("[HokmUI] HokmGameSession reference is missing!");
            return;
        }

        if (dealAnimator != null)
            dealAnimator.Initialize(session.MyPlayerIndex);

        SubscribeToEvents();
        SetupButtons();

        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (roundOverPanel != null) roundOverPanel.SetActive(false);
        if (matchOverPanel != null) matchOverPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (dealAnimator != null)
            dealAnimator.OnLocalCardPlayed -= OnLocalCardPlayed;

        UnsubscribeFromEvents();
    }

    // ════════════ Event Subscription ════════════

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

    // ════════════ Deal Animation Handlers ════════════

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
        Debug.Log($"[UI] HandleDealBatch: player={playerIndex}, cards={cards?.Count}, faceUp={faceUp}");

        if (dealAnimator == null)
        {
            Debug.LogError("[UI] dealAnimator is NULL!");
            return;
        }

        // بازیکن محلی = face-up، بقیه = face-down
        // faceUp پارامتر از سرور میاد ولی ما خودمون تصمیم میگیریم
        bool showFaceUp = (playerIndex == session.MyPlayerIndex) && faceUp;
        StartCoroutine(dealAnimator.DealCardsToPlayer(playerIndex, cards, showFaceUp));
    }

    private void HandleDealAllDone()
    {
        if (dealAnimator != null)
            dealAnimator.OnLocalCardPlayed += OnLocalCardPlayed;

        UpdateScore();
    }

    private void OnLocalCardPlayed(Card card)
    {
        session.RequestPlayCard(card.Id);
    }

    // ════════════ Event Handlers ════════════

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phaseText != null) phaseText.text = $"Phase: {phase}";
    }

    private void HandleHakemMustChooseTrump(int hakemIdx, List<Card> firstFive)
    {
        bool iAmHakem = (session.MyPlayerIndex == hakemIdx);
        if (trumpSelectionPanel != null)
            trumpSelectionPanel.SetActive(iAmHakem);

        for (int i = 0; i < 4; i++)
        {
            if (playerNameTexts == null || i >= playerNameTexts.Length || playerNameTexts[i] == null)
                continue;
            string hakemBadge = (i == hakemIdx) ? " HAKEM" : "";
            int team = i % 2;
            string name = (session.Players != null && i < session.Players.Length)
                ? session.Players[i].DisplayName : $"P{i}";
            playerNameTexts[i].text = $"{name} (T{team}){hakemBadge}";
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
        // ─── Turn indicator با seat index ───
        for (int i = 0; i < 4; i++)
        {
            if (turnIndicators != null && i < turnIndicators.Length && turnIndicators[i] != null)
                turnIndicators[i].color = (i == playerIndex) ? turnHighlight : noTurnColor;
        }
        RefreshPlayableHighlights();
        if (trickInfoText != null)
            trickInfoText.text = $"Trick {session.TrickNumber + 1}/13 | Turn: P{playerIndex}";
    }

    /// <summary>
    /// ★ اصلی‌ترین تغییر: وقتی کارت بازی میشه
    /// بازیکن محلی → CardDealAnimator خودش هندل کرده (از HandleCardPlayed اینجا فقط حریف‌ها)
    /// حریف → PlayRemoteCard صدا بزن تا کارت رو کنه و بره روی میز
    /// </summary>
    private void HandleCardPlayed(int playerIndex, Card card)
    {
        Debug.Log($"[UI] HandleCardPlayed: player={playerIndex}, card={card}, isLocal={playerIndex == session.MyPlayerIndex}");

        if (dealAnimator == null) return;

        if (playerIndex == session.MyPlayerIndex)
        {
            // ─── بازیکن محلی ───
            // کارت قبلاً توسط CardInteraction → HandleCardPlayed در CardDealAnimator
            // از دست حذف شده و به سمت میز انیمیت شده.
            // اینجا فقط tableCardImages رو آپدیت کن (اگه لازمه)
            UpdateTableCardImage(playerIndex, card);
        }
        else
        {
            // ─── حریف ───
            // کارت رو از دست حریف بردار، رو کن، ببر روی میز
            dealAnimator.PlayRemoteCard(playerIndex, card, true);
            UpdateTableCardImage(playerIndex, card);
        }
    }

    /// <summary>
    /// آپدیت تصویر کارت روی میز (Image های ثابت وسط صفحه)
    /// از seat index استفاده میکنه نه playerIndex خام
    /// </summary>
    private void UpdateTableCardImage(int playerIndex, Card card)
    {
        if (tableCardImages == null || cardSpriteData == null) return;

        // ★ مهم: tableCardImages بر اساس seat مرتب شدن (0=south, 1=east, 2=north, 3=west)
        int seat = ToSeatIndex(playerIndex);

        if (seat >= 0 && seat < tableCardImages.Length && tableCardImages[seat] != null)
        {
            tableCardImages[seat].sprite = cardSpriteData.Get(card);
            tableCardImages[seat].gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// همون تبدیل seat که CardDealAnimator داره — اینجا هم لازمه
    /// </summary>
    private int ToSeatIndex(int playerIndex)
    {
        return (playerIndex - session.MyPlayerIndex + 4) % 4;
    }

    private void HandleTrickWon(int winnerIndex, int t0, int t1)
    {
        UpdateScore();

        // کارت‌های روی میز رو با تأخیر پاک کن
        if (dealAnimator != null)
            dealAnimator.ClearTableCards(1.2f);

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

    // ════════════ UI Actions ════════════

    private void OnTrumpClicked(Suit suit) => session.RequestChooseTrump((int)suit);

    private void OnNextRoundClicked()
    {
        if (roundOverPanel != null) roundOverPanel.SetActive(false);
    }

    // ════════════ Playable Highlights ════════════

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

    // ════════════ Table & Score ════════════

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

    // ════════════ Helpers ════════════

    private string GetSuitEmoji(Suit suit) => suit switch
    {
        Suit.Clubs => "♣",
        Suit.Diamonds => "♦",
        Suit.Hearts => "♥",
        Suit.Spades => "♠",
        _ => "?"
    };
}
