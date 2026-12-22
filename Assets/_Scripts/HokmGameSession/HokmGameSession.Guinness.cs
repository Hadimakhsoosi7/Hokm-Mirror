using Hokm;
using Tetra;
using Tetra.Data;

public partial class HokmGameSession
{
    private void ReportGuinnessHand()
    {
        if (IsTutorial || IsCatchingUp || IsSessionPlayback || MatchmakingManager.IsFriendlyMatch ||
            !(gameRules is HokmRules) || !TetraServer.IsOnline) return;

        try
        {
            string id = ClientFlexData["MatchInfo"]["ChatRoomId"].asString;
            if (string.IsNullOrEmpty(id)) return;
            Entity entity = TetraServer.EntityManager.GetEntity("Guinness", ServerEntities.Manager);
            if (entity == null) return;
            var report = new FlexData();
            report["SessionId"].asString = id;
            report["Hand"].asInt = currentHandInRound;
            report["Hakem"].asInt = hakemIndex;
            report["Even"].asInt = team0Tricks;
            report["Odd"].asInt = team1Tricks;
            entity.RPC("ReportHand", reply =>
            {
                if (!reply.Success) GameLog.LogWarning("[Guinness] Hand report failed.");
            }, report);
        }
        catch (System.Exception error)
        {
            GameLog.LogWarning("[Guinness] " + error.Message);
        }
    }
}
