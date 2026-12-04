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
        TetraServer.IsOnline &&
        (long)accountXp + matchXp >= ProgressManager.GetTotalXpRequiredForLevel(ProgressManager.PalaceLevel);

    public override void OnFinishedGame(FinishResult result)
    {
        base.OnFinishedGame(result);
        CurrencyManager.Refresh(() => ProgressManager.Refresh());
        if (ProgressManager.UsesAccountProgression && result != null && !string.IsNullOrEmpty(result.SessionId) &&
            !MatchmakingManager.IsFriendlyMatch &&
            ProgressManager.IsRewardTable(PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty)))
        {
            RewardTransitionData.MatchChestSessionId = result.SessionId;
            RewardTransitionData.MatchChestAccountId = TetraServer.AccountId;
            StartCoroutine(RefreshMatchProgress(result.SessionId));
        }
    }

    private IEnumerator RefreshMatchProgress(string sessionId)
    {
        int accountXp = ProgressManager.XP;
        bool hasPalaceAccess = CanReachPalaceAfterMatch(accountXp, 0);
        if (hasPalaceAccess)
        {
            yield return RefreshMatchChest(sessionId);
            IsMatchChestResolved = true;
        }

        if (!ConfirmedMatchXp.HasValue) yield return RefreshMatchXp(sessionId);
        if (!hasPalaceAccess && ConfirmedMatchXp is int xp && CanReachPalaceAfterMatch(accountXp, xp))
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
