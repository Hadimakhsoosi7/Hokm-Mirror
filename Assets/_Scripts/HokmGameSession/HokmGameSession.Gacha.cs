using Tetra;
using System.Linq;

public partial class HokmGameSession
{
    public override void OnFinishedGame(FinishResult result)
    {
        base.OnFinishedGame(result);
        CurrencyManager.Refresh(() => ProgressManager.Refresh());
        // Rewards are settled by the server's session hook. The client only refreshes their result.
        GameLog.Log("[Gacha] Server FinishedGame received; refreshing settled rewards.");
        if (result != null)
        {
            string scores = string.Join(",", result.Teams.Select(t => t.TeamId + ":" + t.Score));
            string seats = string.Join(",", Members.Select((m, i) => i + ":team=" + m.TeamId + ":player=" + m.PlayerId + ":giveup=" + m.Giveup));
            GameLog.Log($"[Gacha] Finish diagnostics: session={result.SessionId}, localSeat={MyPlayerIndex}, scores=[{scores}], seats=[{seats}]");
        }
        GachaService.Refresh(state =>
        {
            var match = state["LastMatch"];
            GameLog.Log($"[Gacha] Settlement diagnostics: finishedSession={result?.SessionId}, settledSession={match?["SessionId"]}, winner={match?["IsWinner"]}, coins={match?["CoinsGiven"]}, trophy={match?["TrophyChange"]}, chest={match?["Chest"]}");
            CurrencyManager.Refresh(() => ProgressManager.Refresh());
        },
            error => GameLog.LogWarning("[Gacha] Post-match refresh failed: " + error));
    }
}
