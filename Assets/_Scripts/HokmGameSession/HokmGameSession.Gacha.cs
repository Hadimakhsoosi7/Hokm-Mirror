using System;
using System.Collections;
using Hokm;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;

public partial class HokmGameSession
{
    public event Action<int> OnMatchXpConfirmed;
    public int? ConfirmedMatchXp { get; private set; }
    public string ConfirmedMatchChestType { get; private set; }
    internal bool IsMatchChestResolved { get; private set; }
    internal static bool CanReachPalaceAfterMatch(int accountXp, int matchXp) =>
        TetraServer.IsOnline && ProgressManager.IsPalaceUnlocked;

    public override void OnFinishedGame(FinishResult result)
    {
        base.OnFinishedGame(result);
        CurrencyManager.Refresh(() => ProgressManager.Refresh());
        if (result != null && !string.IsNullOrEmpty(result.SessionId) && !MatchmakingManager.IsFriendlyMatch)
            StartCoroutine(RefreshSettlement(result.SessionId));
        if (ProgressManager.UsesAccountProgression && result != null && !string.IsNullOrEmpty(result.SessionId) &&
            !MatchmakingManager.IsFriendlyMatch &&
            ProgressManager.IsRewardTable(PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty)))
        {
            RewardTransitionData.MatchChestSessionId = result.SessionId;
            RewardTransitionData.MatchChestAccountId = TetraServer.AccountId;
            StartCoroutine(RefreshMatchProgress(result.SessionId));
        }
    }

    public JObject MatchReceipt { get; private set; }
    public event Action<int?> OnTrophyResult;
    public int? ConfirmedTrophyChange => (int?)MatchReceipt?["TrophyChange"];

    private IEnumerator RefreshSettlement(string sessionId)
    {
        var economy = TetraServer.EntityManager.GetEntity(ServerEntities.Economy, ServerEntities.Manager);
        if (economy == null) { OnTrophyResult?.Invoke(null); yield break; }
        string accountId = TetraServer.AccountId;
        var request = new Tetra.Data.FlexData();
        request["SessionId"].asString = sessionId;
        for (int attempt = 0; attempt < 5 && MatchReceipt == null; attempt++)
        {
            bool answered = false;
            economy.RPC("ClaimMatchReward", callback =>
            {
                answered = true;
                if (!this || !callback.Success || MatchReceipt != null || TetraServer.AccountId != accountId) return;
                JObject receipt;
                try { receipt = JObject.Parse(callback.Value); }
                catch (Newtonsoft.Json.JsonException) { return; }
                if ((string)receipt["SessionId"] != sessionId || (string)receipt["Status"] != "Success") return;
                MatchReceipt = receipt;
                // Merge the server balance without adding it to the outgoing profile diff.
                if ((int?)receipt["CurrentTrophy"] is int trophy && trophy >= 0)
                    TetraServer.ProfileFlexData.Combine(new JObject
                    {
                        ["Progress"] = new JObject { ["Trophy"] = trophy }
                    }, false);
                if (ProgressManager.UsesAccountProgression && (int?)receipt["XpGiven"] is int xp && xp > 0)
                    ConfirmMatchXp(xp);
                OnTrophyResult?.Invoke(ConfirmedTrophyChange);
                CurrencyManager.Refresh(() => ProgressManager.Refresh());
                if ((bool?)receipt["IsWinner"] == true)
                    DailyWinStreakSync.RefreshConfirmedWin();
            }, request);
            float until = UnityEngine.Time.realtimeSinceStartup + 3f;
            yield return new WaitUntil(() => answered || UnityEngine.Time.realtimeSinceStartup >= until);
            if (MatchReceipt == null) yield return new WaitForSecondsRealtime(.5f);
        }
        if (MatchReceipt == null) OnTrophyResult?.Invoke(null);
    }

    private IEnumerator RefreshMatchProgress(string sessionId)
    {
        yield return RefreshMatchXp(sessionId);
        // The synced profile can lag the settlement that unlocked arena one.
        yield return RefreshMatchChest(sessionId);
        IsMatchChestResolved = true;
    }

    private IEnumerator RefreshMatchXp(string sessionId)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            bool answered = false;
            bool pending = false;
            GachaService.GetMatchXp(sessionId, xp =>
            {
                answered = true;
                ConfirmMatchXp(xp);
            }, error =>
            {
                pending = error == "MatchProgressPending";
                answered = true;
            });
            yield return new WaitUntil(() => answered);
            if (!pending) yield break;
            yield return new WaitForSecondsRealtime(.5f);
        }
    }

    private IEnumerator RefreshMatchChest(string sessionId)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            bool answered = false;
            bool pending = false;
            GachaService.Refresh(state =>
            {
                answered = true;
                if (!this) return;
                if (!(state["LastMatch"] is JObject match) || (string)match["SessionId"] != sessionId)
                {
                    pending = true;
                    return;
                }

                ConfirmedMatchChestType = (string)(match["Chest"] as JObject)?["ChestType"];
                IsMatchChestResolved = true;
                if ((int?)match["XpGiven"] is int xp) ConfirmMatchXp(xp);
            }, _ => answered = true);
            yield return new WaitUntil(() => answered);
            if (!pending) yield break;
            yield return new WaitForSecondsRealtime(.5f);
        }
    }

    private void ConfirmMatchXp(int xp)
    {
        if (ConfirmedMatchXp == xp) return;
        ConfirmedMatchXp = xp;
        OnMatchXpConfirmed?.Invoke(xp);
        ProgressManager.Refresh();
    }
}
