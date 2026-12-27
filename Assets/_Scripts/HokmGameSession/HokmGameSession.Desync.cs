using Hokm;
using Tetra;
using Tetra.Data;
using UnityEngine;

public partial class HokmGameSession
{
    [Header("=== Desync Check ===")]
    [SerializeField, Range(0, 100)] private int desyncSamplePercent = 10;

    // Read-only diagnostics: this must never change any game state.
    private void ReportRoundHashForDesyncCheck()
    {
        try
        {
            string sessionId = ClientFlexData["MatchInfo"]["ChatRoomId"].asString;
            if (string.IsNullOrEmpty(sessionId) || !IsDesyncSampled(sessionId)) return;

            string entityName = MatchmakingManager.UsesTeamLobby ? "MatchEconomy" : ServerEntities.Economy;
            Entity economy = TetraServer.EntityManager.GetEntity(entityName, ServerEntities.Manager);
            if (economy == null) return;

            FlexData request = new FlexData();
            request["SessionId"].asString = sessionId;
            if (MatchmakingManager.UsesTeamLobby) request["Mode"].asString = activeModeName ?? "";
            request["Round"].asInt = currentHandInRound;
            request["Hash"].asString = ComputeRoundStateHash().ToString("x8");
            request["Version"].asString = Application.version;

            string reportedMode = activeModeName ?? "unknown";
            int reportedHand = currentHandInRound;
            economy.RPC("ReportRoundHash", callback =>
            {
                if (!callback.Success)
                {
                    AnalyticsManager.Track("desync_report_failed", new { schema_v = 2, mode = reportedMode,
                        hand = reportedHand, reason = "unknown" });
                    GameLog.LogWarning("[Desync] Round hash report failed.");
                }
            }, request);
        }
        catch (System.Exception exception)
        {
            GameLog.LogWarning("[Desync] Could not report round hash: " + exception.Message);
        }
    }

    // Every client of a session must make the same sampling decision, so this
    // uses its own hash instead of string.GetHashCode.
    private bool IsDesyncSampled(string sessionId)
    {
        uint hash = 2166136261;
        foreach (char character in sessionId)
        {
            hash = HashValue(hash, character);
        }

        return hash % 100 < (uint)Mathf.Clamp(desyncSamplePercent, 0, 100);
    }

    private uint ComputeRoundStateHash()
    {
        uint hash = 2166136261;
        if (MatchmakingManager.UsesTeamLobby && activeModeName == "Friendly")
        {
            hash = HashValue(hash, HokmMatchConfig.I.WinsNeeded);
            foreach (var member in Members) hash = HashValue(hash, member.PlayerId);
        }
        hash = HashValue(hash, currentHandInRound);
        hash = HashValue(hash, redealCountInCurrentHand);
        hash = HashValue(hash, roundSeed);
        hash = HashValue(hash, hakemIndex);
        hash = HashValue(hash, (int)trumpSuit);
        hash = HashValue(hash, trickNumber);
        hash = HashValue(hash, team0Tricks);
        hash = HashValue(hash, team1Tricks);
        hash = HashValue(hash, team0MatchScore);
        hash = HashValue(hash, team1MatchScore);
        if (currentAuction != null) hash = HashValue(hash, winningBid);
        if (liarsGame != null) hash = HashValue(hash, liarsGame.GetStateHash());
        int ruleStateHash = gameRules.GetRoundStateHash();
        if (ruleStateHash != 0) hash = HashValue(hash, ruleStateHash);

        if (gameRules.KittySize > 0 || ruleStateHash != 0)
        {
            hash = HashValue(hash, team0RoundPoints);
            hash = HashValue(hash, team1RoundPoints);
            hash = HashValue(hash, discardedPoints);
        }

        foreach (Card card in playedCardsThisRound)
        {
            hash = HashValue(hash, card.Id);
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            foreach (Card card in players[i].Hand)
            {
                hash = HashValue(hash, card.Id);
            }
        }

        return hash;
    }

    private static uint HashValue(uint hash, int value)
    {
        unchecked
        {
            for (int shift = 0; shift < 32; shift += 8)
            {
                hash ^= (uint)((value >> shift) & 0xFF);
                hash *= 16777619;
            }

            return hash;
        }
    }
}
