using Hokm;

// Read-only helpers for the partner peek. Peeking stays on this device: it sends no
// NetCall and changes no game state, so clients without the feature cannot desync.
public partial class HokmGameSession
{
    public string PeekModeName => activeModeName ?? "";

    public int PartnerIndex => MyPlayerIndex < 0 ? -1 : (MyPlayerIndex + 2) % PLAYER_COUNT;

    /// <summary>The server's session id, or an empty string before the match info arrives.</summary>
    public string PeekSessionId
    {
        get
        {
            try { return ClientFlexData["MatchInfo"]["ChatRoomId"].asStringDef("") ?? ""; }
            catch (System.Exception) { return ""; }
        }
    }

    /// <summary>Unique per trick within a match.</summary>
    public int PeekTrickId => currentHandInRound * 100 + trickNumber;

    public bool SupportsPartnerPeek => !IsTutorial && !IsSessionPlayback && !IsLiarsMode && MyPlayerIndex >= 0;

    /// <summary>True while another player is thinking and the partner still holds a card.</summary>
    public bool CanPeekPartnerNow
    {
        get
        {
            if (!SupportsPartnerPeek || IsLoading || IsCatchingUp) return false;
            if (currentPhase != GamePhase.Playing) return false;
            if (currentTurnIndex < 0 || currentTurnIndex == MyPlayerIndex) return false;
            if (IsBot(MyPlayerIndex) || (hasGivenUp != null && hasGivenUp[MyPlayerIndex])) return false;
            Player partner = players != null && PartnerIndex < players.Length ? players[PartnerIndex] : null;
            return partner != null && partner.Hand != null && partner.Hand.Count > 0;
        }
    }
}
