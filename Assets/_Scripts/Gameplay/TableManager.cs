using UnityEngine;
using CardGame.Core;
using CardGame.Visuals;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using CardGame.Network;

public class TableManager : MonoBehaviour
{
    // ═════════════════════════════════════════════════════════
    //  Singleton
    // ═════════════════════════════════════════════════════════
    public static TableManager Instance;

    // ═════════════════════════════════════════════════════════
    //  Inspector
    // ═════════════════════════════════════════════════════════
    public GameObject cardPrefab;
    public Transform deckSpawnPoint;
    public RectTransform canvasParent;
    public PlayerHand[] allPlayerHands;
    public Transform[] cardSlots;
    public bool forceMeAsHakam = false;

    // ═════════════════════════════════════════════════════════
    //  Private State
    // ═════════════════════════════════════════════════════════
    private DeckManager _deckManager;
    private int _serverHakamIndex;
    private int _localHakamIndex;

    // ── Anti-Echo ──
    private HashSet<string> _dealtCardsHistory = new HashSet<string>();

    // ── Flag‌ها ──
    private bool _isGameStarted = false;
    private bool _isHokmDealingStarted = false;

    // ── Cache ──
    private TrumpSelector _pendingTrumpSelectorUI;

    // ── Callback ──
    public System.Action OnDealingFinished;

    // ═════════════════════════════════════════════════════════
    //  Unity Lifecycle
    // ═════════════════════════════════════════════════════════
    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        InitializeTable();
    }

    private void InitializeTable()
    {
        if (canvasParent == null)
            canvasParent = FindObjectOfType<Canvas>()?.GetComponent<RectTransform>();

        // فقط آفلاین در Awake دک می‌سازیم
        if (!TetraServer.HasGameSession)
            ResetAndShuffleDeck();
    }

    // ═════════════════════════════════════════════════════════
    //  Deck Management
    // ═════════════════════════════════════════════════════════
    public void ResetAndShuffleDeck()
    {
        _deckManager = new DeckManager();
        _deckManager.CreateFullDeck();
        _deckManager.Shuffle();
        _dealtCardsHistory.Clear();
        _isGameStarted = false;
        Debug.Log("[TableManager] Deck reset and shuffled.");
    }

    public DeckManager GetDeck() => _deckManager;

    // ═════════════════════════════════════════════════════════
    //  Full Reset برای دور جدید
    // ═════════════════════════════════════════════════════════
    public void ResetForNewRound()
    {
        // ── Flag‌ها ──
        _isGameStarted = false;
        _isHokmDealingStarted = false;
        _dealtCardsHistory.Clear();

        // ── پاک کردن دست‌ها ──
        if (allPlayerHands != null)
        {
            foreach (var hand in allPlayerHands)
            {
                if (hand != null)
                    hand.ClearHand();
            }
        }

        // ── پاک کردن میز (فقط بصری) ──
        TrickManager.Instance?.ResetTableOnly();

        Debug.Log("[TableManager] ResetForNewRound complete.");
    }

    // ═════════════════════════════════════════════════════════
    //  Deal Round Robin (فقط آفلاین)
    // ═════════════════════════════════════════════════════════
    public IEnumerator DealRoundRobin(int startIndex, int cardsPerPlayer, int rounds = 1)
    {
        if (allPlayerHands == null || allPlayerHands.Length == 0)
        {
            Debug.LogError("[TableManager] allPlayerHands is null/empty!");
            yield break;
        }

        for (int r = 0; r < rounds; r++)
        {
            for (int i = 0; i < allPlayerHands.Length; i++)
            {
                int localTarget = (startIndex + i) % allPlayerHands.Length;
                yield return StartCoroutine(DealCardsToPlayerRoutine(localTarget, cardsPerPlayer));
                yield return new WaitForSeconds(0.05f);
            }
        }
    }

    public IEnumerator DealCardsToPlayerRoutine(int playerIndex, int count)
    {
        for (int i = 0; i < count; i++)
        {
            DealOneCard(playerIndex);
            yield return new WaitForSeconds(0.1f);
        }
    }

    // ═════════════════════════════════════════════════════════
    //  Deal One Card
    // ═════════════════════════════════════════════════════════
    public void DealOneCard(int playerIndex, CardModel networkModel = null)
    {
        if (cardPrefab == null)
        {
            Debug.LogError("[TableManager] cardPrefab is null!");
            return;
        }

        if (allPlayerHands == null || playerIndex < 0 || playerIndex >= allPlayerHands.Length)
        {
            Debug.LogError($"[TableManager] Invalid playerIndex={playerIndex}");
            return;
        }

        // ── مدل کارت ──
        CardModel model = networkModel;

        if (model == null)
        {
            if (_deckManager == null)
            {
                Debug.LogError("[TableManager] DeckManager is null!");
                return;
            }
            model = _deckManager.DrawCard();
            if (model == null)
            {
                Debug.LogWarning("[TableManager] Deck exhausted!");
                return;
            }
        }

        // ── Anti-Echo: جلوگیری از کارت تکراری ──
        string cardId = $"{model.Data.suit}_{model.Data.rank}";
        if (_dealtCardsHistory.Contains(cardId))
        {
            Debug.LogWarning($"[TableManager] Card {cardId} already dealt! Skipping.");
            return;
        }
        _dealtCardsHistory.Add(cardId);

        // ── تنظیم مدل ──
        model.OwnerIndex = playerIndex;
        model.IsFaceUp = (playerIndex == 0);

        // ── ایجاد و تنظیم کارت ──
        GameObject cardObj = Instantiate(
            cardPrefab,
            allPlayerHands[playerIndex].transform
        );

        if (deckSpawnPoint != null)
            cardObj.transform.position = deckSpawnPoint.position;

        cardObj.transform.localScale = Vector3.one;

        CardView view = cardObj.GetComponent<CardView>()
                     ?? cardObj.GetComponentInChildren<CardView>();

        if (view != null)
        {
            view.Setup(model);
            allPlayerHands[playerIndex].AddCard(view);
        }
        else
        {
            Debug.LogError($"[TableManager] CardView not found on prefab!");
        }

        Debug.Log($"[TableManager] Dealt {cardId} → player[{playerIndex}]. " +
                  $"Hand size: {allPlayerHands[playerIndex].cardsInHand.Count}");
    }

    // ═════════════════════════════════════════════════════════
    //  Move Card To Table
    // ═════════════════════════════════════════════════════════
    public void MoveCardToTable(CardView cardView, int playerIndex)
    {
        if (cardView == null)
        {
            Debug.LogError("[TableManager] MoveCardToTable: cardView is null!");
            return;
        }

        if (canvasParent == null)
        {
            Debug.LogError("[TableManager] canvasParent is null!");
            return;
        }

        cardView.transform.SetParent(canvasParent);
        cardView.transform.SetAsLastSibling();

        // کارت‌های حریف روی‌رو نشان داده می‌شوند
        if (playerIndex != 0)
            cardView.SetFaceUp(true);

        if (cardSlots == null || playerIndex >= cardSlots.Length || cardSlots[playerIndex] == null)
        {
            Debug.LogError($"[TableManager] Invalid cardSlot for playerIndex={playerIndex}");
            return;
        }

        Vector3 targetPosition = cardSlots[playerIndex].position;

        if (CardAnimator.Instance != null)
            CardAnimator.Instance.MoveToPoint(cardView.transform, targetPosition, 0.3f);
        else
            cardView.transform.position = targetPosition;
    }

    // ═════════════════════════════════════════════════════════
    //  Start Hokm Dealing (entry point)
    // ═════════════════════════════════════════════════════════
    public void StartHokmDealing(int serverHakamIndex, TrumpSelector uiRef)
    {
        if (_isHokmDealingStarted)
        {
            Debug.LogWarning("[TableManager] StartHokmDealing already running! Ignoring.");
            return;
        }
        _isHokmDealingStarted = true;

        _serverHakamIndex = serverHakamIndex;
        _localHakamIndex = TetraServer.HasGameSession
                            ? SeatMapper.ServerToLocal(serverHakamIndex)
                            : serverHakamIndex;

        // ── ریست state ──
        _isGameStarted = false;
        _dealtCardsHistory.Clear();

        if (GameManager.Instance != null)
            GameManager.Instance.isRoundActive = false;

        // ── پاک کردن دست‌ها ──
        if (allPlayerHands != null)
        {
            foreach (var hand in allPlayerHands)
            {
                if (hand != null) hand.ClearHand();
            }
        }

        // ── پاک کردن کارت‌های روی میز (فقط بصری) ──
        TrickManager.Instance?.ResetTableOnly();

        if (!TetraServer.HasGameSession)
        {
            // ── آفلاین ──
            ResetAndShuffleDeck();
            StartCoroutine(HokmSequenceOffline(_localHakamIndex, uiRef));
        }
        else
        {
            // ── آنلاین: فقط منتظر NetCall از سرور ──
            _pendingTrumpSelectorUI = uiRef;
            Debug.Log("[TableManager] Online mode: waiting for server NetCalls.");
        }
    }

    // ═════════════════════════════════════════════════════════
    //  Offline Sequence
    // ═════════════════════════════════════════════════════════
    private IEnumerator HokmSequenceOffline(int localHakamIndex, TrumpSelector uiRef)
    {
        yield return new WaitForSeconds(0.6f);

        // ── 5 کارت اول برای انتخاب حکم ──
        yield return StartCoroutine(DealRoundRobin(localHakamIndex, 5, 1));
        yield return new WaitForSeconds(0.5f);

        // ── آفلاین: مستقیم TrumpSelector نشان داده می‌شود ──
        ShowTrumpSelector(localHakamIndex, uiRef);

        // ── بعد از انتخاب حکم، ادامه deal توسط TrumpSelector.OnTrumpSelected ──
        // که DealRemainingCards را صدا می‌زند
    }

    // ── Deal کارت‌های باقی‌مانده آفلاین (9 کارت برای هر بازیکن) ──
    public IEnumerator DealRemainingCardsOffline(int localHakamIndex)
    {
        // هر بازیکن ۸ کارت دیگر نیاز دارد (5 اول، 8 باقی = 13 کل؟)
        // یا 4 + 4 کارت؟ — بر اساس قوانین بازی خودت تنظیم کن
        yield return StartCoroutine(DealRoundRobin(localHakamIndex, 4, 1));
        yield return new WaitForSeconds(0.2f);
        yield return StartCoroutine(DealRoundRobin(localHakamIndex, 4, 1));

        Debug.Log("[TableManager] DealRemainingCardsOffline complete.");

        // ── شروع بازی آفلاین ──
        _isGameStarted = true;
        _isHokmDealingStarted = false;

        OnDealingFinished?.Invoke();
    }

    // ═════════════════════════════════════════════════════════
    //  Check Dealing Finished (فقط آنلاین)
    // ═════════════════════════════════════════════════════════
    public void CheckDealingFinished()
    {
        // ✅ آفلاین: این متد هیچ‌کاری نمی‌کند
        if (!TetraServer.HasGameSession) return;

        // ✅ جلوگیری از اجرای چندباره
        if (_isGameStarted) return;

        // ── شمارش کل کارت‌های deal شده (از history) ──
        int total = _dealtCardsHistory.Count;

        if (total < 52)
        {
            Debug.Log($"[TableManager] CheckDealingFinished: {total}/52 cards dealt.");
            return;
        }

        // ── 52 کارت کامل ──
        _isGameStarted = true;
        _isHokmDealingStarted = false;

        Debug.Log("[TableManager] All 52 cards dealt (online). Notifying...");

        // ✅ فقط UI به‌روز می‌شود — StartTurn را HokmGameSession.HostDealingRoutine میفرستد
        OnDealingFinished?.Invoke();
    }

    // ═════════════════════════════════════════════════════════
    //  Trump Selector (فقط آفلاین — آنلاین از HokmGameSession)
    // ═════════════════════════════════════════════════════════
    private void ShowTrumpSelector(int localHakamIndex, TrumpSelector uiRef)
    {
        TrumpSelector targetUI = uiRef;

        if (targetUI == null && HokmGameManager.Instance != null)
            targetUI = HokmGameManager.Instance.trumpSelectorUI;

        if (targetUI == null)
            targetUI = FindObjectOfType<TrumpSelector>();

        if (targetUI == null)
        {
            Debug.LogWarning("[TableManager] TrumpSelector not found!");
            return;
        }

        if (localHakamIndex == 0)
        {
            // ── بازیکن محلی حکام است ──
            targetUI.ShowPanel();
            Debug.Log("[TableManager] Showing TrumpSelector for local Hakam.");
        }
        else
        {
            // ── آفلاین: AI انتخاب می‌کند ──
            StartCoroutine(AutoSelectTrump(targetUI));
            Debug.Log("[TableManager] AI will select trump (offline).");
        }
    }

    private IEnumerator AutoSelectTrump(TrumpSelector targetUI)
    {
        yield return new WaitForSeconds(1.0f);
        int randomSuit = Random.Range(0, 4);
        targetUI.OnTrumpButtonClicked(randomSuit);
        Debug.Log($"[TableManager] AI selected trump: {(CardGame.Core.Suit)randomSuit}");
    }

    // ═════════════════════════════════════════════════════════
    //  Helper
    // ═════════════════════════════════════════════════════════

    // ── شمارش کارت‌های فعلی در دست‌ها (نه کل dealt) ──
    private int GetTotalCardsInHands()
    {
        if (allPlayerHands == null) return 0;
        int total = 0;
        foreach (var hand in allPlayerHands)
        {
            if (hand != null)
                total += hand.cardsInHand.Count;
        }
        return total;
    }
}
