using UnityEngine;
using System;
using Tetra;

public class LeaderboardManager : MonoBehaviour
{
    public static LeaderboardManager Instance { get; private set; }

    public TetraServer.Leaderboard.Result GlobalResult { get; private set; }
    public TetraServer.Leaderboard.Result WeeklyResult { get; private set; }
    public TetraServer.Leaderboard.Result DailyResult { get; private set; }

    public event Action<string> OnLeaderboardLoaded;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else Destroy(gameObject);
    }

    public void FetchGlobal(Action<TetraServer.Leaderboard.Result> callback = null)
    {
        TetraServer.Leaderboard.Get("Global", (result) =>
        {
            GlobalResult = result;
            OnLeaderboardLoaded?.Invoke("Global");
            callback?.Invoke(result);
        }, gameObject);
    }

    public void FetchWeekly(Action<TetraServer.Leaderboard.Result> callback = null)
    {
        TetraServer.Leaderboard.Get("Weekly", (result) =>
        {
            WeeklyResult = result;
            OnLeaderboardLoaded?.Invoke("Weekly");
            callback?.Invoke(result);
        }, gameObject);
    }

    public void FetchDaily(Action<TetraServer.Leaderboard.Result> callback = null)
    {
        TetraServer.Leaderboard.Get("Daily", (result) =>
        {
            DailyResult = result;
            OnLeaderboardLoaded?.Invoke("Daily");
            callback?.Invoke(result);
        }, gameObject);
    }

    public void FetchAll(Action onComplete = null)
    {
        int completed = 0;
        Action check = () => { if (++completed >= 3) onComplete?.Invoke(); };
        FetchGlobal((_) => check());
        FetchWeekly((_) => check());
        FetchDaily((_) => check());
    }

    public void AddTrophy(int amount, string desc = "Game Win")
    {
        TetraServer.Resource.Earn("Trophy", amount, desc);
    }

    public void RemoveTrophy(int amount, string desc = "Game Loss")
    {
        TetraServer.Resource.Drain("Trophy", amount, desc);
    }

    public int GetCurrentTrophy()
    {
        return (int)TetraServer.Resource.Get("Trophy", 0);
    }
}
