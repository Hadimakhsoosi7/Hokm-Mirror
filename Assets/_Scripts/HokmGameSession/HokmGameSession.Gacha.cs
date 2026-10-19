using Tetra;

public partial class HokmGameSession
{
    public override void OnFinishedGame(FinishResult result)
    {
        base.OnFinishedGame(result);
        // Rewards are settled by the server's session hook. The client only refreshes their result.
        UnityEngine.Debug.Log("[Gacha] Server FinishedGame received; refreshing settled rewards.");
        GachaService.Refresh(_ => CurrencyManager.Refresh(() => ProgressManager.Refresh()),
            error => UnityEngine.Debug.LogWarning("[Gacha] Post-match refresh failed: " + error));
    }
}
