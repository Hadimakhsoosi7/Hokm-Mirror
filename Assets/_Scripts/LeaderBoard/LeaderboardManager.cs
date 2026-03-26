/*using UnityEngine;
using System;
using System.Collections.Generic;
using Tetra;

public class LeaderboardManager : MonoBehaviour
{
    public static LeaderboardManager Instance { get; private set; }

    // ─── نتایج کش‌شده ───
    public List<CustomLeaderboard.Row> GlobalRows { get; private set; } = new List<CustomLeaderboard.Row>();
    public List<CustomLeaderboard.Row> WeeklyRows { get; private set; } = new List<CustomLeaderboard.Row>();
    public List<CustomLeaderboard.Row> DailyRows { get; private set; } = new List<CustomLeaderboard.Row>();

    // ─── رویدادها ───
    /// <summary>پارامتر: نام لیدربورد ("Global" / "Weekly" / "Daily")</summary>
    public event Action<string> OnLeaderboardLoaded;

    // ─── تنظیمات ───
    [Header("Settings")]
    [SerializeField] private int topCount = 50;

    // نام‌های لیدربورد روی سرور
    private const string LB_GLOBAL = "Global";
    private const string LB_WEEKLY = "Weekly";
    private const string LB_DAILY = "Daily";

    // ─────────────────────────────────────────
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ══════════════════════════════════════════
    //  FETCH
    // ══════════════════════════════════════════

    public void FetchGlobal(Action<List<CustomLeaderboard.Row>> callback = null)
    {
        FetchLeaderboard(LB_GLOBAL, (rows) =>
        {
            GlobalRows = rows;
            OnLeaderboardLoaded?.Invoke(LB_GLOBAL);
            callback?.Invoke(rows);
        });
    }

    public void FetchWeekly(Action<List<CustomLeaderboard.Row>> callback = null)
    {
        FetchLeaderboard(LB_WEEKLY, (rows) =>
        {
            WeeklyRows = rows;
            OnLeaderboardLoaded?.Invoke(LB_WEEKLY);
            callback?.Invoke(rows);
        });
    }

    public void FetchDaily(Action<List<CustomLeaderboard.Row>> callback = null)
    {
        FetchLeaderboard(LB_DAILY, (rows) =>
        {
            DailyRows = rows;
            OnLeaderboardLoaded?.Invoke(LB_DAILY);
            callback?.Invoke(rows);
        });
    }

    public void FetchAll(Action onComplete = null)
    {
        int completed = 0;
        Action check = () =>
        {
            if (++completed >= 3)
                onComplete?.Invoke();
        };

        FetchGlobal((_) => check());
        FetchWeekly((_) => check());
        FetchDaily((_) => check());
    }

    // ══════════════════════════════════════════
    //  SCORE — ثبت امتیاز
    // ══════════════════════════════════════════

    /// <summary>
    /// ثبت تروفی در هر ۳ لیدربورد
    /// </summary>
    /// <param name="amount">مقدار (مثبت = برد، منفی = باخت)</param>
    /// <param name="metaData">اطلاعات اضافی JSON (اختیاری)</param>
    public void SubmitScore(int amount, string metaData = "")
    {
        string entityId = TetraServer.AccountId;

        if (string.IsNullOrEmpty(entityId))
        {
            Debug.LogWarning("[LeaderboardManager] AccountId is null — cannot submit score.");
            return;
        }

        // اگر metaData خالیه، یه JSON ساده با نام بازیکن بفرست
        if (string.IsNullOrEmpty(metaData))
        {
            metaData = $"{{\"nickname\":\"{TetraServer.Nickname}\"}}";
        }

        CustomLeaderboardManager.IncValue(LB_GLOBAL, entityId, amount, metaData);
        CustomLeaderboardManager.IncValue(LB_WEEKLY, entityId, amount, metaData);
        CustomLeaderboardManager.IncValue(LB_DAILY, entityId, amount, metaData);
    }

    /// <summary>اضافه کردن تروفی (برد)</summary>
    public void AddTrophy(int amount, string desc = "Game Win")
    {
        SubmitScore(amount, $"{{\"nickname\":\"{TetraServer.Nickname}\",\"desc\":\"{desc}\"}}");
    }

    /// <summary>کم کردن تروفی (باخت) — مقدار منفی ارسال میشه</summary>
    public void RemoveTrophy(int amount, string desc = "Game Loss")
    {
        SubmitScore(-Mathf.Abs(amount), $"{{\"nickname\":\"{TetraServer.Nickname}\",\"desc\":\"{desc}\"}}");
    }

    // ══════════════════════════════════════════
    //  HELPER — گرفتن لیدربورد عمومی
    // ══════════════════════════════════════════

    private void FetchLeaderboard(string boardName, Action<List<CustomLeaderboard.Row>> callback)
    {
        CustomLeaderboardManager.Get(boardName, (CustomLeaderboard leaderboard) =>
        {
            if (leaderboard == null)
            {
                Debug.LogWarning($"[LeaderboardManager] Leaderboard '{boardName}' is null.");
                callback?.Invoke(new List<CustomLeaderboard.Row>());
                return;
            }

            leaderboard.TopList(topCount, (rowsResult) =>
            {
                if (rowsResult == null || !rowsResult.Success)
                {
                    Debug.LogWarning($"[LeaderboardManager] TopList failed for '{boardName}': {rowsResult?.ErrorMessage}");
                    callback?.Invoke(new List<CustomLeaderboard.Row>());
                    return;
                }

                List<CustomLeaderboard.Row> rows = new List<CustomLeaderboard.Row>();
                foreach (var row in rowsResult.Item)
                {
                    rows.Add(row);
                }

                callback?.Invoke(rows);
            });
        });
    }

    // ══════════════════════════════════════════
    //  UTILITY
    // ══════════════════════════════════════════

    /// <summary>گرفتن لیست کش‌شده بر اساس نام</summary>
    public List<CustomLeaderboard.Row> GetCachedRows(string boardName)
    {
        switch (boardName)
        {
            case LB_GLOBAL: return GlobalRows;
            case LB_WEEKLY: return WeeklyRows;
            case LB_DAILY: return DailyRows;
            default:
                Debug.LogWarning($"[LeaderboardManager] Unknown board: {boardName}");
                return new List<CustomLeaderboard.Row>();
        }
    }

    /// <summary>پیدا کردن رتبه بازیکن فعلی در لیست کش‌شده</summary>
    public int GetMyRank(string boardName)
    {
        var rows = GetCachedRows(boardName);
        string myId = TetraServer.AccountId;

        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].entityId == myId)
                return i + 1; // رتبه از ۱ شروع میشه
        }

        return -1; // پیدا نشد
    }

    /// <summary>پیدا کردن امتیاز بازیکن فعلی در لیست کش‌شده</summary>
    public float GetMyScore(string boardName)
    {
        var rows = GetCachedRows(boardName);
        string myId = TetraServer.AccountId;

        foreach (var row in rows)
        {
            if (row.entityId == myId)
                return row.score;
        }

        return 0;
    }
}
*/