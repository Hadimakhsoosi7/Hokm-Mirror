using CardGame.AI;
using CardGame.Core;
using CardGame.Visuals;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using UnityEngine;

public class HokmGameManager : GameSessionBase
{
    public static HokmGameManager Instance { get; private set; }

    [Header("Sub-Managers & UI")]
    public TableManager tableManager;
    public CardVisualController visualController;
    public SuitSelectionUI suitSelectionUI;

    [Header("AI Settings")]
    [Tooltip("Index 0 to 3. Check the box if that player is an AI.")]
    public bool[] isAI = new bool[4] { false, true, true, true };

    private DeckManager deckManager;

    // State Variables
    public int MyServerIndex { get; private set; }
    public int HakemServerIndex { get; private set; } = -1;
    public int CurrentHokmSuit { get; private set; } = -1;

    // Server memory to track all players' hands (crucial for AI & validation)
    private List<CardData>[] serverPlayerHands = new List<CardData>[4];

    // ==========================================
    // Phase 5: Gameplay State Variables
    // ==========================================
    public int currentTurnIndex = -1;
    public int trickLeaderIndex = -1; // Who started the current trick
    public Suit? leadSuit = null;     // The suit of the first card played in the current trick (Zamineh)

    // Tracks the 4 cards played in the current trick
    private List<CardData> currentTrickCards = new List<CardData>();
    public int team1Score = 0; // Team: Players 0 and 2
    public int team2Score = 0; // Team: Players 1 and 3

    // Human Input Variables
    private bool isWaitingForHumanInput = false;
    private bool hasHumanPlayedCard = false; 
    private CardData humanPlayedCard;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        deckManager = new DeckManager();

        for (int i = 0; i < 4; i++)
        {
            serverPlayerHands[i] = new List<CardData>();
        }
    }

    private IEnumerator Start()
    {
        yield return null;

        MyServerIndex = GetMyServerIndex();
        tableManager.Initialize(MyServerIndex);

        yield return StartCoroutine(IECall_StartRoundSequence());
    }

    private void OnEnable()
    {
        if (suitSelectionUI != null)
            suitSelectionUI.OnSuitSelected += SendHokmSelectionToServer;
    }

    private void OnDisable()
    {
        if (suitSelectionUI != null)
            suitSelectionUI.OnSuitSelected -= SendHokmSelectionToServer;
    }

    private int GetMyServerIndex()
    {
        return 0; // Temporarily set to 0 for local testing
    }

    public int GetNetworkRandom(int min, int max)
    {
        return base.RandomRange(min, max);
    }

    // ==========================================
    // Core Game Sequences
    // ==========================================

    public IEnumerator IECall_StartRoundSequence()
    {
        yield return StartCoroutine(IECall_DetermineHakemSequence());

        visualController.ClearTable();
        deckManager.CreateAndShuffle(GetNetworkRandom);

        for (int i = 0; i < 4; i++)
        {
            serverPlayerHands[i].Clear();
        }

        yield return StartCoroutine(IECall_DealFirstFiveCardsSequence());
        yield return StartCoroutine(IEWait_ForHokmSuitSelection());
        yield return StartCoroutine(IECall_DealRemainingCardsSequence());

        visualController.SortLocalPlayerHand();

        // Reset Scores for the new round
        team1Score = 0;
        team2Score = 0;

        yield return StartCoroutine(IECall_PlayGameSequence());
    }

    private IEnumerator IECall_DetermineHakemSequence()
    {
        deckManager.CreateAndShuffle(GetNetworkRandom);
        int currentPlayer = 0;
        HakemServerIndex = -1;

        while (HakemServerIndex == -1)
        {
            if (deckManager.IsEmpty())
            {
                deckManager.CreateAndShuffle(GetNetworkRandom);
            }

            CardData drawnCard = deckManager.DrawCard();
            Transform targetSlot = tableManager.GetSlot(currentPlayer);

            visualController.AnimateCardDeal(drawnCard, targetSlot, true);
            yield return new WaitForSeconds(visualController.dealSpeed);

            if (drawnCard.NetworkId % 13 == 12) // Checking for King
            {
                HakemServerIndex = currentPlayer;
                Debug.Log($"[GameManager] Hakem is Player {HakemServerIndex}");

                yield return new WaitForSeconds(1.5f);
                break;
            }

            currentPlayer = (currentPlayer + 1) % 4;
        }
    }

    private IEnumerator IECall_DealFirstFiveCardsSequence()
    {
        int dealTarget = HakemServerIndex;

        for (int p = 0; p < 4; p++)
        {
            for (int i = 0; i < 5; i++)
            {
                CardData drawnCard = deckManager.DrawCard();
                Transform targetSpline = tableManager.GetSpline(dealTarget);
                bool isLocalPlayer = (dealTarget == MyServerIndex);

                serverPlayerHands[dealTarget].Add(drawnCard);
                visualController.AnimateCardDeal(drawnCard, targetSpline, isLocalPlayer);

                yield return new WaitForSeconds(visualController.dealSpeed * 0.5f);
            }
            dealTarget = (dealTarget + 1) % 4;
        }
    }

    private IEnumerator IEWait_ForHokmSuitSelection()
    {
        CurrentHokmSuit = -1;

        if (isAI[HakemServerIndex])
        {
            if (MyServerIndex != HakemServerIndex)
            {
                suitSelectionUI.ShowWaiting();
            }

            yield return new WaitForSeconds(2.0f);

            List<CardData> hakemCards = serverPlayerHands[HakemServerIndex];
            Suit aiSelectedTrump = HokmAI.ChooseTrump(hakemCards);

            OnServerBroadcastHokmSuit((int)aiSelectedTrump);
        }
        else
        {
            if (MyServerIndex == HakemServerIndex)
            {
                suitSelectionUI.ShowSelection();
            }
            else
            {
                suitSelectionUI.ShowWaiting();
            }

            while (CurrentHokmSuit == -1)
            {
                yield return null;
            }
        }

        suitSelectionUI.HideAll();
        yield return new WaitForSeconds(0.5f);
    }

    private void SendHokmSelectionToServer(int suitIndex)
    {
        OnServerBroadcastHokmSuit(suitIndex);
    }

    public void OnServerBroadcastHokmSuit(int suitIndex)
    {
        CurrentHokmSuit = suitIndex;
        Debug.Log($"[GameManager] Hokm Suit Selected: {(Suit)CurrentHokmSuit}");
    }

    private IEnumerator IECall_DealRemainingCardsSequence()
    {
        int dealTarget = HakemServerIndex;

        for (int p = 0; p < 4; p++)
        {
            for (int i = 0; i < 8; i++)
            {
                CardData drawnCard = deckManager.DrawCard();
                Transform targetSpline = tableManager.GetSpline(dealTarget);
                bool isLocalPlayer = (dealTarget == MyServerIndex);

                serverPlayerHands[dealTarget].Add(drawnCard);
                visualController.AnimateCardDeal(drawnCard, targetSpline, isLocalPlayer);

                yield return new WaitForSeconds(visualController.dealSpeed * 0.2f);
            }
            dealTarget = (dealTarget + 1) % 4;
        }
    }

    // ==========================================
    // Phase 5: Core Gameplay Loop
    // ==========================================

    private IEnumerator IECall_PlayGameSequence()
    {
        Debug.Log("[GameManager] ----- GAMEPLAY STARTED -----");

        int roundStarterIndex = HakemServerIndex;

        while (team1Score < 7 && team2Score < 7)
        {
            currentTrickCards.Clear();
            leadSuit = null;
            trickLeaderIndex = roundStarterIndex;
            currentTurnIndex = roundStarterIndex;

            // 4 Players take their turns
            for (int turn = 0; turn < 4; turn++)
            {
                yield return StartCoroutine(IEWait_ForPlayerTurn(currentTurnIndex));
                currentTurnIndex = (currentTurnIndex + 1) % 4;
            }

            // Wait a moment so players can see the 4 cards on the table
            yield return new WaitForSeconds(1.5f);

            // Evaluate who won the trick
            roundStarterIndex = EvaluateTrickAndGetWinner();

            Debug.Log($"[GameManager] Score -> Team 1: {team1Score} | Team 2: {team2Score}");

            // --- ✨ بخش اصلاح شده ✨ ---
            // فقط ۴ کارتی که وسط میز افتاده‌اند را پاک می‌کنیم (به کارت‌های توی دست بازیکنان کاری نداریم)
            TableManager.Instance.ClearCardsFromTable();
            yield return new WaitForSeconds(0.5f);
            // ---------------------------
        }

        Debug.Log($"[GameManager] ----- ROUND FINISHED ----- Winner: Team {(team1Score == 7 ? "1" : "2")}");

        // TODO: Start a new round completely based on who won
    }


    private IEnumerator IEWait_ForPlayerTurn(int playerIndex)
    {
        Debug.Log($"[GameManager] Waiting for Player {playerIndex} to play...");

        if (isAI[playerIndex])
        {
            yield return new WaitForSeconds(1.2f);

            List<CardData> aiHand = serverPlayerHands[playerIndex];
            if (aiHand.Count > 0)
            {
                CardData selectedCard = HokmAI.ChooseCardToPlay(aiHand, leadSuit, (Suit)CurrentHokmSuit);
                PlayCard(playerIndex, selectedCard);
            }
        }
        else
        {
            if (playerIndex == MyServerIndex)
            {
                Debug.Log("[GameManager] It is your turn! Please select a card.");

                isWaitingForHumanInput = true;
                hasHumanPlayedCard = false; 

                yield return new WaitUntil(() => hasHumanPlayedCard);

                PlayCard(playerIndex, humanPlayedCard);
            }
            else
            {
                Debug.Log($"[GameManager] Waiting for network Player {playerIndex}...");
                yield return new WaitForSeconds(1.0f);
            }
        }
    }

    // ==========================================
    // Logic, Validation & Evaluation
    // ==========================================

    /// <summary>
    /// This method should be called by your CardInteractionHandler when a user clicks/drags a card.
    /// </summary>
    public bool TryPlayHumanCard(CardData selectedCard)
    {
        if (!isWaitingForHumanInput) return false;

        if (!IsMoveValid(selectedCard, MyServerIndex))
        {
            Debug.LogWarning("[GameManager] Invalid Move! You must follow the lead suit (Zamineh).");
            return false;
        }

        humanPlayedCard = selectedCard;
        hasHumanPlayedCard = true;
        isWaitingForHumanInput = false;

        return true; 
    }

    public bool IsMoveValid(CardData card, int playerIndex)
    {
        if (leadSuit == null) return true;
        if (card.suit == leadSuit.Value) return true;

        foreach (CardData c in serverPlayerHands[playerIndex])
        {
            if (c.suit == leadSuit.Value) return false;
        }

        return true;
    }

    // اضافه کردن فضای نام Visuals اگر از قبل در بالای GameManager نیست
    // using CardGame.Visuals; 

    public void PlayCard(int playerIndex, CardData card)
    {
        Debug.Log($"[GameManager] Player {playerIndex} played {card.rank} of {card.suit}");

        if (currentTrickCards.Count == 0)
        {
            leadSuit = card.suit;
            Debug.Log($"[GameManager] Lead Suit (Zamineh) set to: {leadSuit}");
        }

        currentTrickCards.Add(card);
        serverPlayerHands[playerIndex].Remove(card);

        CardView cardViewToMove = FindCardView(playerIndex, card);

        if (cardViewToMove != null)
        {
            // --- اضافه شدن این بخش برای رو کردن کارت‌های حریف ---
            if (!cardViewToMove.Model.IsFaceUp)
            {
                cardViewToMove.Model.IsFaceUp = true;
                cardViewToMove.Setup(cardViewToMove.Model); // رفرش کردن تکسچر و ظاهر کارت
            }
            // ----------------------------------------------------

            TableManager.Instance.MoveCardToTable(cardViewToMove, playerIndex);
        }
        else
        {
            Debug.LogError($"[GameManager] Could not find the physical CardView for {card.rank} of {card.suit} to move it to the table!");
        }
    }


    /// <summary>
    /// متد کمکی برای پیدا کردن آبجکت گرافیکی کارت بر اساس دیتا
    /// </summary>
    private CardView FindCardView(int playerIndex, CardData targetCard)
    {
        // کلمه true اضافه شد تا حتی کارت‌های غیرفعال شده را هم جستجو کند
        CardView[] allCards = FindObjectsOfType<CardView>(true);

        foreach (CardView cardView in allCards)
        {
            if (cardView.Model != null)
            {
                if (cardView.Model.Data.suit == targetCard.suit &&
                    cardView.Model.Data.rank == targetCard.rank)
                {
                    return cardView;
                }
            }
        }

        CardInteractionHandler[] allHandlers = FindObjectsOfType<CardInteractionHandler>(true);
        foreach (CardInteractionHandler handler in allHandlers)
        {
            if (handler.myCardData.suit == targetCard.suit &&
                handler.myCardData.rank == targetCard.rank)
            {
                return handler.GetComponent<CardView>();
            }
        }

        // -------- بخش دیباگ حرفه‌ای (اگر کارت پیدا نشود) --------
        Debug.LogError($"[GameManager] CRITICAL: Could not find {targetCard.rank} of {targetCard.suit}!");
        Debug.LogError($"[GameManager] Total CardViews in scene: {allCards.Length} | Total Handlers: {allHandlers.Length}");

        // چاپ کردن دیتای تمام کارت‌هایی که گرافیک کلاینت در اختیار دارد
        foreach (CardInteractionHandler handler in allHandlers)
        {
            Debug.Log($"[Client Has Card] {handler.myCardData.rank} of {handler.myCardData.suit} | Parent: {handler.transform.parent.name}");
        }
        // --------------------------------------------------------

        return null;
    }





    private int EvaluateTrickAndGetWinner()
    {
        int winningCardIndex = 0;
        CardData winningCard = currentTrickCards[0];
        Suit hokmSuit = (Suit)CurrentHokmSuit;

        for (int i = 1; i < 4; i++)
        {
            CardData currentCard = currentTrickCards[i];

            bool isCurrentHokm = (currentCard.suit == hokmSuit);
            bool isWinningHokm = (winningCard.suit == hokmSuit);

            // Condition 1: Boresh (Current is Hokm, winning card is NOT Hokm)
            if (isCurrentHokm && !isWinningHokm)
            {
                winningCard = currentCard;
                winningCardIndex = i;
            }
            // Condition 2: Higher Hokm (Both are Hokm, current is higher rank)
            else if (isCurrentHokm && isWinningHokm && currentCard.rank > winningCard.rank)
            {
                winningCard = currentCard;
                winningCardIndex = i;
            }
            // Condition 3: Normal progression (Suits match lead suit, current is higher rank)
            else if (!isWinningHokm && currentCard.suit == leadSuit.Value && currentCard.rank > winningCard.rank)
            {
                winningCard = currentCard;
                winningCardIndex = i;
            }
        }

        // Calculate actual player index using modulo arithmetic
        int trickWinnerIndex = (trickLeaderIndex + winningCardIndex) % 4;
        Debug.Log($"[GameManager] Player {trickWinnerIndex} wins the trick!");

        // Update Scores
        if (trickWinnerIndex == 0 || trickWinnerIndex == 2) team1Score++;
        else team2Score++;

        return trickWinnerIndex;
    }
}
