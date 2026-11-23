using System;
using System.Collections;
using Hokm;
using Tetra;
using UnityEngine;

public partial class HokmGameSession
{
    public event Action<int> OnMatchXpConfirmed;
    public int? ConfirmedMatchXp { get; private set; }

    public override void OnFinishedGame(FinishResult result)
    {
        base.OnFinishedGame(result);
        CurrencyManager.Refresh(() => ProgressManager.Refresh());
        if (ProgressManager.UsesAccountProgression && result != null && !MatchmakingManager.IsFriendlyMatch &&
            ProgressManager.IsRewardTable(PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty)))
            StartCoroutine(RefreshMatchProgress(result.SessionId));
    }

    private IEnumerator RefreshMatchProgress(string sessionId)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            bool answered = false;
            bool pending = false;
            GachaService.GetMatchXp(sessionId, xp =>
            {
                ConfirmedMatchXp = xp;
                answered = true;
                OnMatchXpConfirmed?.Invoke(xp);
                ProgressManager.Refresh();
                if (ProgressManager.CurrentLevel >= ProgressManager.PalaceLevel)
                    GachaService.Refresh();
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
}
