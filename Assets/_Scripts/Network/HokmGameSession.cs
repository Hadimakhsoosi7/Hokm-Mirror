using CardGame.Core;
using CardGame.Network;
using CardGame.Visuals;
using System.Collections;
using System.Linq;
using Tetra;
using UnityEngine;

public class HokmGameSession : GameSessionBase
{
    // ─────────────────────────────────────────────────────────
    //  Singleton
    // ─────────────────────────────────────────────────────────
    public static HokmGameSession Instance { get; private set; }

    // ─────────────────────────────────────────────────────────
    //  Cache رفرنس‌ها
    // ─────────────────────────────────────────────────────────
    private HakamPicker _hakamPicker;
    private TrumpSelector _trumpSelector;
    private TableManager _tableManager;
    private TrickManager _trickManager;
    private GameManager _gameManager;

    // ─────────────────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────────────────
    private int _hakamServerIndex = -1;
    private bool _trumpSelected = false;
    private int _currentLeaderServerIndex = 0;
    private bool _dealingStarted = false; // ← جلوگیری از start مجدد
    private bool _startTurnSent = false; // ← جلوگیری از ReceiveStartTurn دوگانه

    // ─────────────────────────────────────────────────────────
    //  Helper: آیا این دستگاه Host است؟
    // ─────────────────────────────────────────────────────────
    private bool AmIHost =>
        Members != null && Members.Count > 0 && Members[0].Owner;

    // ═════════════════════════════════════════════════════════
    //  Unity / Network Lifecycle
    // ═════════════════════════════════════════════════════════

    public override void Awake()
    {
        base.Awake();

        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    public override void NetStart()
    {
        base.NetStart();
        Debug.Log($"[HokmGameSession] NetStart | Members: {Members?.Count}");

        _hakamPicker = FindObjectOfType<HakamPicker>();
        _trumpSelector = FindObjectOfType<TrumpSelector>();
        _tableManager = TableManager.Instance;
        _trickManager = TrickManager.Instance;
        _gameManager = GameManager.Instance;

        if (_hakamPicker == null) Debug.LogError("[HGS] HakamPicker not found!");
        if (_trumpSelector == null) Debug.LogError("[HGS] TrumpSelector not found!");
        if (_tableManager == null) Debug.LogError("[HGS] TableManager not found!");
        if (_trickManager == null) Debug.LogError("[HGS] TrickManager not found!");
        if (_gameManager == null) Debug.LogError("[HGS] GameManager not found!");
    }

    public override void OnSessionStart()
    {
        base.OnSessionStart();
        Debug.Log($"[HokmGameSession] OnSessionStart | Members: {Members?.Count}");

        if (Members == null || Members.Count == 0)
        {
            Debug.LogError("[HGS] Members list is null or empty!");
            return;
        }

        // ── پیدا کردن ایندکس سرور خودم ──
        SessionMember myPlayer = Members.Find(m => m.Owner);
        if (myPlayer == null)
        {
            Debug.LogError("[HGS] Local player not found in Members!");
            return;
        }

        SeatMapper.MyServerIndex = Members.IndexOf(myPlayer);
        Debug.Log($"[HGS] My server index: {SeatMapper.MyServerIndex}");

        // ── ریست state برای بازی جدید ──
        _trumpSelected = false;
        _dealingStarted = false;
        _startTurnSent = false;

        // ── فقط Host روتین را شروع میکنه ──
        if (AmIHost)
        {
            Debug.Log("[HGS] I am Host → starting HostHakamPickingRoutine");
            IECall(HostHakamPickingRoutine());
        }
        else
        {
            Debug.Log("[HGS] I am Client → waiting for server NetCalls...");
        }
    }

    // ═════════════════════════════════════════════════════════
    //  HOST ROUTINES
    // ═════════════════════════════════════════════════════════

    private IEnumerator HostHakamPickingRoutine()
    {
        yield return IEWait(1f);

        if (_tableManager == null)
        {
            Debug.LogError("[HGS] TableManager is null in HostHakamPickingRoutine!");
            yield break;
        }

        _tableManager.ResetAndShuffleDeck();
        DeckManager deck = _tableManager.GetDeck();

        int currentSeat = 0;
        bool hakamFound = false;

        for (int attempts = 0; attempts < 52; attempts++)
        {
            if (deck.IsEmpty)
            {
                Debug.LogWarning("[HGS] Deck empty mid-hakam → reshuffling...");
                _tableManager.ResetAndShuffleDeck();
                deck = _tableManager.GetDeck();
            }

            CardModel model = deck.DrawCard();
            if (model == null)
            {
                Debug.LogError("[HGS] DrawCard returned null! Aborting.");
                yield break;
            }

            NetCall("ReceiveHakamCard",
                    currentSeat,
                    (int)model.Data.suit,
                    (int)model.Data.rank);

            if (model.Data.rank == Rank.Ace)
            {
                _hakamServerIndex = currentSeat;
                hakamFound = true;
                Debug.Log($"[HGS] Hakam found → server seat {_hakamServerIndex}");
                break;
            }

            currentSeat = (currentSeat + 1) % 4;
            yield return IEWait(0.6f);
        }

        if (!hakamFound)
        {
            Debug.LogError("[HGS] Hakam NOT found after 52 attempts!");
            yield break;
        }

        // ── به حکام بگو پنل رو نشون بده ──
        NetCall("ReceiveShowTrumpSelector", _hakamServerIndex);

        // ── شروع روتین deal (منتظر trump میمونه) ──
        IECall(HostDealingRoutine());
    }

    // ─────────────────────────────────────────────────────────
    //  روتین deal کارت‌های بازی
    // ─────────────────────────────────────────────────────────
    private IEnumerator HostDealingRoutine()
    {
        Debug.Log("[HGS] HostDealingRoutine → waiting for trump...");

        yield return new WaitUntil(() => _trumpSelected);

        // ── guard: فقط یک بار ──
        if (_dealingStarted)
        {
            Debug.LogWarning("[HGS] HostDealingRoutine already started! Ignoring.");
            yield break;
        }
        _dealingStarted = true;

        Debug.Log("[HGS] Trump selected! Starting game deal...");
        yield return IEWait(0.5f);

        _tableManager.ResetAndShuffleDeck();
        DeckManager deck = _tableManager.GetDeck();

        if (deck == null)
        {
            Debug.LogError("[HGS] Deck is null in HostDealingRoutine!");
            yield break;
        }

        // ── 3 راند: 5، 4، 4 کارت از حکام ──
        int[] cardsPerRound = { 5, 4, 4 };
        int totalDealt = 0;

        foreach (int roundCount in cardsPerRound)
        {
            for (int i = 0; i < 4; i++)
            {
                int targetSeat = (_hakamServerIndex + i) % 4;

                for (int c = 0; c < roundCount; c++)
                {
                    if (deck.IsEmpty)
                    {
                        Debug.LogError("[HGS] Deck exhausted during game deal!");
                        yield break;
                    }

                    CardModel card = deck.DrawCard();
                    if (card == null)
                    {
                        Debug.LogError("[HGS] DrawCard returned null during deal!");
                        yield break;
                    }

                    NetCall("ReceiveGameCard",
                            targetSeat,
                            (int)card.Data.suit,
                            (int)card.Data.rank);

                    totalDealt++;
                    yield return IEWait(0.05f);
                }

                yield return IEWait(0.1f);
            }

            yield return IEWait(0.3f);
        }

        Debug.Log($"[HGS] Deal done! Total: {totalDealt} cards");

        // ── ارسال شروع نوبت ──
        // ✅ فقط Host اینجا NetCall میزنه — TableManager دیگر نمیزند
        _currentLeaderServerIndex = _hakamServerIndex;
        _startTurnSent = true;
        NetCall("ReceiveStartTurn", _hakamServerIndex);
    }

    // ═════════════════════════════════════════════════════════
    //  NET CALLS  (همه کلاینت‌ها دریافت میکنن)
    // ═════════════════════════════════════════════════════════

    public void ReceiveHakamCard(int serverSeatIndex, int suitInt, int rankInt)
    {
        if (_hakamPicker == null)
        {
            Debug.LogError("[HGS] HakamPicker is null!");
            return;
        }

        CardData data = new CardData((Suit)suitInt, (Rank)rankInt);
        CardModel model = new CardModel(data);
        _hakamPicker.OnCardReceivedFromServer(model, serverSeatIndex);
    }

    // ─────────────────────────────────────────────────────────
    public void ReceiveShowTrumpSelector(int hakamServerIndex)
    {
        int localHakam = SeatMapper.ServerToLocal(hakamServerIndex);
        Debug.Log($"[HGS] ReceiveShowTrumpSelector | " +
                  $"hakamServer={hakamServerIndex}, localHakam={localHakam}");

        if (localHakam == 0)
        {
            if (_trumpSelector == null)
            {
                Debug.LogError("[HGS] TrumpSelector is null!");
                return;
            }
            _trumpSelector.ShowPanel();
            Debug.Log("[HGS] Trump panel shown to local hakam.");
        }
        else
        {
            Debug.Log("[HGS] I am not hakam. Waiting for trump selection...");
        }
    }

    // ─────────────────────────────────────────────────────────
    public void ReceiveTrumpSelection(int suitInt)
    {
        Suit selectedSuit = (Suit)suitInt;
        Debug.Log($"[HGS] ReceiveTrumpSelection | suit={selectedSuit}");

        // ✅ اول flag ← HostDealingRoutine از WaitUntil خارج میشه
        _trumpSelected = true;

        if (_trickManager != null)
            _trickManager.SetTrumpSuit(selectedSuit);
        else
            Debug.LogError("[HGS] TrickManager is null in ReceiveTrumpSelection!");

        if (_trumpSelector != null)
            _trumpSelector.ShowTrumpIndicator(selectedSuit);
        else
            Debug.LogError("[HGS] TrumpSelector is null in ReceiveTrumpSelection!");
    }

    // ─────────────────────────────────────────────────────────
    public void ReceiveGameCard(int serverTargetIndex, int suitInt, int rankInt)
    {
        if (_tableManager == null)
        {
            Debug.LogError("[HGS] TableManager is null in ReceiveGameCard!");
            return;
        }

        CardData data = new CardData((Suit)suitInt, (Rank)rankInt);
        CardModel model = new CardModel(data);
        int localIndex = SeatMapper.ServerToLocal(serverTargetIndex);

        _tableManager.DealOneCard(localIndex, model);

        // ✅ CheckDealingFinished فقط بصری چک میکنه — StartTurn را Host میفرسته
        _tableManager.CheckDealingFinished();
    }

    // ─────────────────────────────────────────────────────────
    //  نوبت شروع بازی ← بعد از deal کامل یا برد هر دست
    // ─────────────────────────────────────────────────────────
    public void ReceiveStartTurn(int leaderServerIndex)
    {
        int localLeader = SeatMapper.ServerToLocal(leaderServerIndex);
        Debug.Log($"[HGS] ReceiveStartTurn | " +
                  $"serverLeader={leaderServerIndex}, localLeader={localLeader}");

        if (_gameManager == null)
        {
            Debug.LogError("[HGS] GameManager is null in ReceiveStartTurn!");
            return;
        }

        _gameManager.StartNextTrick(localLeader);
    }

    // ─────────────────────────────────────────────────────────
    //  پایان یک دست ← توسط TrickManager.CleanTable صدا زده میشه
    // ─────────────────────────────────────────────────────────
    public void OnTrickFinished(int winnerLocalIndex)
    {
        int winnerServerIndex = SeatMapper.LocalToServer(winnerLocalIndex);
        _currentLeaderServerIndex = winnerServerIndex;

        Debug.Log($"[HGS] OnTrickFinished | " +
                  $"localWinner={winnerLocalIndex}, serverWinner={winnerServerIndex}");

        // ✅ فقط Host NetCall میزنه
        if (AmIHost)
        {
            NetCall("ReceiveStartTurn", winnerServerIndex);
        }
    }

    // ─────────────────────────────────────────────────────────
    //  ارسال کارت بازی‌شده (توسط GameManager.AITurnRoutine صدا زده نمیشه)
    //  توسط PlayerHand.RequestPlayCard در حالت آنلاین صدا زده میشه
    // ─────────────────────────────────────────────────────────
    public void SendPlayCard(int playerServerIndex, int suit, int rank)
    {
        Debug.Log($"[HGS] SendPlayCard | server={playerServerIndex} " +
                  $"suit={suit} rank={rank}");
        NetCall("ReceivePlayCard", playerServerIndex, suit, rank);
    }

    // ─────────────────────────────────────────────────────────
    //  دریافت کارت بازی‌شده (همه کلاینت‌ها)
    // ─────────────────────────────────────────────────────────
    public void ReceivePlayCard(int playerServerIndex, int suit, int rank)
    {
        if (_tableManager == null)
        {
            Debug.LogError("[HGS] TableManager is null in ReceivePlayCard!");
            return;
        }

        int localIndex = SeatMapper.ServerToLocal(playerServerIndex);
        var allHands = _tableManager.allPlayerHands;

        if (localIndex < 0 || localIndex >= allHands.Length)
        {
            Debug.LogError($"[HGS] Invalid localIndex={localIndex} " +
                           $"(serverIndex={playerServerIndex}, total={allHands.Length})");
            return;
        }

        PlayerHand ownerHand = allHands[localIndex];
        if (ownerHand == null)
        {
            Debug.LogError($"[HGS] PlayerHand[{localIndex}] is null!");
            return;
        }

        // ── پیدا کردن کارت در دست ──
        CardView targetCard = ownerHand.cardsInHand
            .FirstOrDefault(c =>
                (int)c.Model.Data.suit == suit &&
                (int)c.Model.Data.rank == rank);

        if (targetCard == null)
        {
            Debug.LogError($"[HGS] Card ({(Suit)suit} {(Rank)rank}) " +
                           $"not found in hand[{localIndex}]!");
            return;
        }

        // ── جلوگیری از بازی تکراری ──
        if (_trickManager != null)
        {
            bool alreadyPlayed = _trickManager.cardsOnTable.Any(c =>
                (int)c.Model.Data.suit == suit &&
                (int)c.Model.Data.rank == rank &&
                c.Model.OwnerIndex == localIndex);

            if (alreadyPlayed)
            {
                Debug.LogWarning($"[HGS] Duplicate play ignored for localIndex={localIndex}");
                return;
            }
        }

        // ── اجرای بازی کارت ──
        ownerHand.RemoveCard(targetCard);
        _tableManager.MoveCardToTable(targetCard, localIndex);
        _trickManager?.RegisterPlayedCard(targetCard);
        _gameManager?.OnCardPlayed();
    }
}
