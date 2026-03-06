using CardGame.AI;
using CardGame.Core;
using CardGame.Network;
using CardGame.Visuals;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Game State")]
    public int currentTurnIndex;
    public bool isWaitingForMove = false;
    public bool isRoundActive = false;

    [Header("AI Settings")]
    public AIDifficulty aiDifficulty = AIDifficulty.Medium;

    [Tooltip("تیک صندلی‌هایی که بات هستند را روشن کنید.")]
    public bool[] isBotSeat = new bool[4] { false, true, true, true };

    // ─────────────────────────────────────────────────────────
    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // ═════════════════════════════════════════════════════════
    //  START GAME
    // ═════════════════════════════════════════════════════════

    /// <summary>اولین بار بازی شروع میشه (فقط آفلاین)</summary>
    public void StartGame(int startingPlayer)
    {
        isRoundActive = true;
        currentTurnIndex = startingPlayer;
        Debug.Log($"<color=green>[GameManager] Game Started. Starting Player: {startingPlayer}</color>");
        BeginTurn();
    }

    /// <summary>
    /// بعد از deal کامل یا برد یک دست — هم آنلاین هم آفلاین.
    /// آنلاین: توسط HokmGameSession.ReceiveStartTurn صدا میشه.
    /// آفلاین: توسط TrickManager.CleanTable صدا میشه.
    /// </summary>
    public void StartNextTrick(int winnerIndex)
    {
        isRoundActive = true;
        currentTurnIndex = winnerIndex;
        Debug.Log($"<color=cyan>[GameManager] New Trick. Leader: {winnerIndex}</color>");
        BeginTurn();
    }

    // ═════════════════════════════════════════════════════════
    //  TURN LOGIC
    // ═════════════════════════════════════════════════════════

    private void BeginTurn()
    {
        if (!isRoundActive) return;

        isWaitingForMove = true;
        bool isOnline = TetraServer.HasGameSession;

        Debug.Log($"[GameManager] --- Turn: Seat {currentTurnIndex} | Online: {isOnline} ---");

        if (isOnline)
        {
            BeginTurnOnline();
        }
        else
        {
            BeginTurnOffline();
        }
    }

    // ─────────────────────────────────────────────────────────
    //  آفلاین: seat 0 انسان، بقیه بات
    // ─────────────────────────────────────────────────────────
    private void BeginTurnOffline()
    {
        if (currentTurnIndex == 0 && !isBotSeat[0])
        {
            // بازیکن محلی — کارت‌ها فعال میشن
            TableManager.Instance
                        .allPlayerHands[0]
                        .RefreshHandInteractivity(TrickManager.Instance.leadSuit);
        }
        else if (isBotSeat[currentTurnIndex])
        {
            // بات — AI بازی میکنه
            StopCoroutine(nameof(AITurnRoutine));
            StartCoroutine(nameof(AITurnRoutine));
        }
    }

    // ─────────────────────────────────────────────────────────
    //  آنلاین: فقط اگر نوبت این دستگاه باشه عمل میکنیم
    // ─────────────────────────────────────────────────────────
    private void BeginTurnOnline()
    {
        // currentTurnIndex = local seat index (0=پایین، 1=چپ، 2=بالا، 3=راست)
        // seat 0 = همیشه بازیکن محلی این دستگاه

        if (currentTurnIndex != 0)
        {
            // نوبت بازیکن روی دستگاه دیگه‌ست — منتظر ReceivePlayCard از سرور
            Debug.Log($"[GameManager] Waiting for remote player at seat {currentTurnIndex}...");
            return;
        }

        // نوبت بازیکن این دستگاه
        TableManager.Instance
                    .allPlayerHands[0]
                    .RefreshHandInteractivity(TrickManager.Instance.leadSuit);
    }

    // ═════════════════════════════════════════════════════════
    //  ON CARD PLAYED
    // ═════════════════════════════════════════════════════════

    /// <summary>
    /// بعد از هر کارت بازی‌شده صدا میشه.
    /// آنلاین: توسط HokmGameSession.ReceivePlayCard صدا میشه.
    /// آفلاین: توسط PlayerHand.RequestPlayCard یا AITurnRoutine صدا میشه.
    /// </summary>
    public void OnCardPlayed()
    {
        isWaitingForMove = false;

        // کارت‌های بازیکن محلی را غیرفعال کن
        var hands = TableManager.Instance?.allPlayerHands;
        if (hands != null && hands.Length > 0)
            hands[0].RefreshHandInteractivity(null);

        // اگر ۴ کارت روی میز → TrickManager نتیجه رو حل میکنه
        if (TrickManager.Instance != null &&
            TrickManager.Instance.cardsPlayedThisTrick >= 4)
        {
            Debug.Log("[GameManager] 4 cards played → TrickManager resolves trick.");
            return;
        }

        bool isOnline = TetraServer.HasGameSession;

        if (isOnline)
        {
            // آنلاین: نوبت را از سرور نمیگیریم اینجا
            // HokmGameSession.ReceiveStartTurn نوبت بعدی رو تنظیم میکنه
            Debug.Log("[GameManager] Online: waiting for server next turn signal.");
        }
        else
        {
            // آفلاین: نوبت بعدی را خودمان محاسبه میکنیم
            currentTurnIndex = (currentTurnIndex + 1) % 4;
            StartCoroutine(DelayedBeginTurn(0.7f));
        }
    }

    private IEnumerator DelayedBeginTurn(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (isRoundActive) BeginTurn();
    }

    // ═════════════════════════════════════════════════════════
    //  AI TURN (فقط آفلاین)
    // ═════════════════════════════════════════════════════════

    private IEnumerator AITurnRoutine()
    {
        Debug.Log($"<color=orange>[GameManager] AI thinking... seat={currentTurnIndex}</color>");

        if (!isBotSeat[currentTurnIndex])
        {
            Debug.LogWarning($"[GameManager] Seat {currentTurnIndex} is not a bot!");
            yield break;
        }

        yield return new WaitForSeconds(1.0f);

        if (!isRoundActive)
        {
            Debug.LogWarning("[GameManager] Round not active. AI abort.");
            yield break;
        }

        var hands = TableManager.Instance?.allPlayerHands;
        var trick = TrickManager.Instance;

        if (hands == null || currentTurnIndex >= hands.Length)
        {
            Debug.LogError($"[GameManager] Invalid hand index: {currentTurnIndex}");
            yield break;
        }

        PlayerHand aiHand = hands[currentTurnIndex];

        if (aiHand == null || aiHand.cardsInHand.Count == 0)
        {
            Debug.LogWarning($"[GameManager] AI hand empty at seat {currentTurnIndex}");
            yield break;
        }

        // ── انتخاب کارت ──
        CardView selectedCard = AICardPicker.SelectCard(
            aiHand.cardsInHand,
            trick.leadSuit,
            trick.trumpSuit,
            aiDifficulty
        );

        if (selectedCard == null)
        {
            Debug.LogError($"[GameManager] AICardPicker returned null for seat {currentTurnIndex}");
            yield break;
        }

        if (!isRoundActive) yield break;

        Debug.Log($"<color=yellow>[GameManager] AI seat={currentTurnIndex} plays: " +
                  $"{selectedCard.Model.Data.suit} {selectedCard.Model.Data.rank}</color>");

        // ── بازی کارت ──
        // آفلاین: مستقیم RequestPlayCard
        // آنلاین: نباید AI داشته باشیم (همه انسان‌اند)
        aiHand.RequestPlayCard(selectedCard);
    }

    // ═════════════════════════════════════════════════════════
    //  RESET
    // ═════════════════════════════════════════════════════════

    public void ResetForNewRound()
    {
        isRoundActive = false;
        isWaitingForMove = false;
        currentTurnIndex = 0;
        StopAllCoroutines();
        Debug.Log("[GameManager] Reset for new round.");
    }
}
