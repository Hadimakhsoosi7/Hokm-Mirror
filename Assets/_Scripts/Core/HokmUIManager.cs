using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Hokm;

/// <summary>
/// Online Hokm game UI controller.
/// Only the local player (MyPlayerIndex) can interact; other players' hands are display-only.
/// All actions are routed through Request → NetCall pipeline.
/// </summary>
public class HokmUIManager : MonoBehaviour
{
    [Header("Session Object")]
    [SerializeField] private HokmGameSession session;

    [Header("Player Hand Panels (4 panels)")]
    [SerializeField] private Transform[] playerHandContainers;

    [Header("Center Table")]
    [SerializeField] private TextMeshProUGUI[] tableCardTexts;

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

    [Header("Card Button Prefab")]
    [SerializeField] private GameObject cardButtonPrefab;

    [Header("Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color playableColor = new Color(0.7f, 1f, 0.7f);
    [SerializeField] private Color notPlayableColor = new Color(0.5f, 0.5f, 0.5f);
    [SerializeField] private Color turnHighlight = Color.yellow;
    [SerializeField] private Color noTurnColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);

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
    }

    private void OnDestroy() => UnsubscribeFromEvents();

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

    // ════════════ Event Handlers ════════════

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phaseText != null) phaseText.text = $"Phase: {phase}";
    }

    private void HandleHakemMustChooseTrump(int hakemIdx, List<Card> firstFive)
    {
        RefreshPlayerHand(hakemIdx);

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
        for (int i = 0; i < 4; i++) RefreshPlayerHand(i);
        ClearTable();
        UpdateScore();
    }

    private void HandleTurnChanged(int playerIndex)
    {
        for (int i = 0; i < 4; i++)
        {
            if (turnIndicators != null && i < turnIndicators.Length && turnIndicators[i] != null)
                turnIndicators[i].color = (i == playerIndex) ? turnHighlight : noTurnColor;
        }
        RefreshPlayableHighlights();
        if (trickInfoText != null)
            trickInfoText.text = $"Trick {session.TrickNumber + 1}/13 | Turn: P{playerIndex}";
    }

    private void HandleCardPlayed(int playerIndex, Card card)
    {
        if (tableCardTexts != null && playerIndex < tableCardTexts.Length && tableCardTexts[playerIndex] != null)
        {
            tableCardTexts[playerIndex].text = card.ToEmojiString();
            tableCardTexts[playerIndex].color = GetSuitColor(card.Suit);
        }
        RefreshPlayerHand(playerIndex);
    }

    private void HandleTrickWon(int winnerIndex, int t0, int t1)
    {
        UpdateScore();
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
        // Round over panel already shows match score via HandleRoundOver
    }

    private void HandleMatchOver(int winningTeam)
    {
        if (roundOverPanel != null) roundOverPanel.SetActive(false);

        if (matchOverPanel != null)
        {
            matchOverPanel.SetActive(true);
            if (matchOverText != null)
                matchOverText.text = $"🏆 Team {winningTeam} Wins the Match!\n" +
                    $"Final: {session.Team0MatchScore} - {session.Team1MatchScore}";
        }
    }

    // ════════════ UI Actions ════════════

    private void OnTrumpClicked(Suit suit) => session.RequestChooseTrump((int)suit);

    private void OnNextRoundClicked()
    {
        if (roundOverPanel != null) roundOverPanel.SetActive(false);
    }

    private void OnCardClicked(int playerIndex, Card card)
    {
        if (playerIndex != session.MyPlayerIndex) return;
        session.RequestPlayCard(card.Id);
    }

    // ════════════ Hand Rendering ════════════

    private void RefreshPlayerHand(int playerIndex)
    {
        if (session?.Players == null) return;
        if (playerHandContainers == null || playerIndex >= playerHandContainers.Length) return;

        Transform container = playerHandContainers[playerIndex];
        if (container == null) return;

        for (int i = container.childCount - 1; i >= 0; i--)
            Destroy(container.GetChild(i).gameObject);

        Player player = session.Players[playerIndex];
        List<Card> hand = player.Hand;

        for (int c = 0; c < hand.Count; c++)
        {
            Card card = hand[c];
            GameObject btnObj = (cardButtonPrefab != null)
                ? Instantiate(cardButtonPrefab, container)
                : CreateFallbackCardButton(container, card);

            TextMeshProUGUI cardText = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (cardText != null)
            {
                cardText.text = card.ToEmojiString();
                cardText.color = GetSuitColor(card.Suit);
            }

            Button btn = btnObj.GetComponent<Button>();
            if (btn != null)
            {
                int pIdx = playerIndex;
                Card captured = card;
                btn.onClick.AddListener(() => OnCardClicked(pIdx, captured));
                btn.interactable = (playerIndex == session.MyPlayerIndex);
            }
        }
    }

    private void RefreshPlayableHighlights()
    {
        if (session == null || session.CurrentPhase != GamePhase.Playing) return;

        int myIdx = session.MyPlayerIndex;
        if (playerHandContainers == null || myIdx >= playerHandContainers.Length) return;

        Transform container = playerHandContainers[myIdx];
        if (container == null) return;

        Player player = session.Players[myIdx];
        List<Card> playable = (myIdx == session.CurrentTurnIndex)
            ? session.GetPlayableCardsForPlayer(myIdx) : new List<Card>();

        for (int c = 0; c < container.childCount && c < player.Hand.Count; c++)
        {
            Button btn = container.GetChild(c).GetComponent<Button>();
            Image img = container.GetChild(c).GetComponent<Image>();
            if (btn == null || img == null) continue;

            if (myIdx == session.CurrentTurnIndex)
            {
                bool isPlayable = playable.Contains(player.Hand[c]);
                btn.interactable = isPlayable;
                img.color = isPlayable ? playableColor : notPlayableColor;
            }
            else
            {
                btn.interactable = false;
                img.color = normalColor;
            }
        }
    }

    private GameObject CreateFallbackCardButton(Transform parent, Card card)
    {
        GameObject btnObj = new GameObject($"Card_{card.ToShortString()}");
        btnObj.transform.SetParent(parent, false);

        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(70, 100);
        btnObj.AddComponent<Image>().color = Color.white;
        btnObj.AddComponent<Button>();

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(btnObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 16;
        tmp.color = Color.black;
        return btnObj;
    }

    // ════════════ Table & Score ════════════

    private void ClearTable()
    {
        if (tableCardTexts == null) return;
        for (int i = 0; i < tableCardTexts.Length; i++)
            if (tableCardTexts[i] != null) { tableCardTexts[i].text = "—"; tableCardTexts[i].color = Color.gray; }
    }

    private void UpdateScore()
    {
        if (scoreText != null && session != null)
            scoreText.text = $"T0: {session.Team0Tricks} | T1: {session.Team1Tricks}  " +
                $"[Match: {session.Team0MatchScore}-{session.Team1MatchScore}]";
    }

    // ════════════ Helpers ════════════

    private Color GetSuitColor(Suit suit) => suit switch
    {
        Suit.Hearts => Color.red,
        Suit.Diamonds => new Color(1f, 0.5f, 0f),
        Suit.Clubs => new Color(0.1f, 0.5f, 0.1f),
        Suit.Spades => new Color(0.1f, 0.1f, 0.3f),
        _ => Color.black
    };

    private string GetSuitEmoji(Suit suit) => suit switch
    {
        Suit.Clubs => "♣",
        Suit.Diamonds => "♦",
        Suit.Hearts => "♥",
        Suit.Spades => "♠",
        _ => "?"
    };
}
