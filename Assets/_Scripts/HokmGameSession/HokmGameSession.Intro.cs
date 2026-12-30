using System.Collections;
using Tetra;
using UnityEngine;

public partial class HokmGameSession
{
    public const string MatchIntroVersionInputKey = "MatchIntroVersion";
    public const int MatchIntroVersion = 2;
    public const float MatchIntroAnimationSeconds = 2.3f;
    public const float MatchIntroPostDelaySeconds = 0.5f;

    // Only extend the shared deal clock when every human supports the palace zoom.
    public const string PalaceIntroVersionInputKey = "PalaceIntroVersion";
    public const int PalaceIntroVersion = 1;
    public const string FriendlyHostInputKey = "FriendlyHost";
    public const float PalaceIntroSeconds = 3.2f;
    private const float PalaceLoadGraceSeconds = 4f;

    private float palaceIntroDuration;
    private bool palaceViewReady;
    private float palaceViewDeadline;

    /// <summary>True once the member list has decided whether this table shows a palace.</summary>
    public bool IsPalaceTableResolved { get; private set; }
    public string PalaceHostAccountId { get; private set; }
    public bool HasPalaceIntro => palaceIntroDuration > 0f;

    private bool matchIntroEnabled;
    private bool matchIntroPending;
    private bool matchIntroStarted;
    private readonly bool[] matchIntroReady = new bool[PLAYER_COUNT];
    private const float MatchIntroReadyTimeoutSeconds = 20f;
    private float matchIntroReadyDeadline;
    private float nextMatchIntroReadySendTime;
    private float matchIntroStartTime;

    public bool HasMatchIntro => matchIntroEnabled;
    public bool IsMatchIntroPending => matchIntroPending;
    // The badges play first. The palace zoom follows on the same clock when there is one.
    public bool HasMatchIntroStarted => matchIntroStarted;
    public float MatchIntroElapsed => matchIntroStarted ? Mathf.Max(0f, Time - matchIntroStartTime) : 0f;

    private void PrepareMatchIntro()
    {
        matchIntroEnabled = SupportsMatchIntro();
        matchIntroPending = matchIntroEnabled;
        matchIntroReadyDeadline = Time + MatchIntroReadyTimeoutSeconds;
        PreparePalaceIntro();

        GameLog.Log(matchIntroEnabled
            ? "[MatchIntro] Enabled; waiting for human scene readiness. Bots do not need readiness."
            : "[MatchIntro] Skipped: tutorial, incomplete roster, or a human client with an older intro protocol.");

        if (matchIntroEnabled)
            CardInteraction.CanAllCardsInteract = false;
    }

    // Only shared session data may affect the deal clock. Never wait on a local profile to choose a host.
    private void PreparePalaceIntro()
    {
        PalaceHostAccountId = null;
        bool allSupport = true;
        bool lobbyHost = activeModeName == "Friendly";
        // Regular matches publish a stable PlayerId after the season rollover, including on replay.
        int hostId = !IsTutorial && !lobbyHost && ClientFlexData != null
            ? ClientFlexData["MatchInfo"]["PalaceHostPlayerId"].asIntDef(-1) : -1;
        if (!IsTutorial && Members != null)
            foreach (SessionMember member in Members)
            {
                if (member == null || member.Type != MemberType.Player) continue;
                var input = member.InputFlexData;
                if (input == null || input[PalaceIntroVersionInputKey].asIntDef(0) != PalaceIntroVersion)
                    allSupport = false;
                bool isHost = lobbyHost
                    ? input != null && input[FriendlyHostInputKey].asIntDef(0) == 1
                    : hostId >= 0 && member.PlayerId == hostId;
                if (PalaceHostAccountId == null && isHost)
                    PalaceHostAccountId = member.AccountId;
            }

        if (string.IsNullOrEmpty(PalaceHostAccountId)) PalaceHostAccountId = null;
        palaceIntroDuration = matchIntroEnabled && allSupport && PalaceHostAccountId != null ? PalaceIntroSeconds : 0f;
        palaceViewReady = palaceIntroDuration <= 0f;
        palaceViewDeadline = UnityEngine.Time.unscaledTime + PalaceLoadGraceSeconds;
        IsPalaceTableResolved = true;
    }

    /// <summary>The palace is on screen or cannot be loaded. Until then this client delays its ready packet briefly.</summary>
    public void MarkPalaceViewReady() => palaceViewReady = true;

    private void TrySendMatchIntroReady()
    {
        if (!matchIntroPending || matchIntroStarted || IsLoading || IsCatchingUp ||
            !TetraServer.IsConnected || MyPlayerIndex < 0 || MyPlayerIndex >= PLAYER_COUNT ||
            matchIntroReady[MyPlayerIndex] ||
            (!palaceViewReady && UnityEngine.Time.unscaledTime < palaceViewDeadline) ||
            UnityEngine.Time.unscaledTime < nextMatchIntroReadySendTime)
            return;

        nextMatchIntroReadySendTime = UnityEngine.Time.unscaledTime + 1f;
        // Only the echoed packet can start the shared clock, never a local callback.
        NetCall(nameof(Net_MatchIntroReady), MyPlayerIndex);
    }

    public void Net_MatchIntroReady(int playerIndex)
    {
        if (!matchIntroPending || matchIntroStarted || playerIndex < 0 || playerIndex >= PLAYER_COUNT ||
            Members[playerIndex].Type != MemberType.Player)
            return;

        matchIntroReady[playerIndex] = true;
        for (int i = 0; i < PLAYER_COUNT; i++)
            if (Members[i].Type == MemberType.Player && !matchIntroReady[i]) return;

        BeginSharedMatchIntro();
    }

    private void BeginSharedMatchIntro()
    {
        matchIntroStarted = true;
        matchIntroStartTime = Time;
        GameLog.Log($"[MatchIntro] Started at session time {Time:F2}; opening deal follows after " +
            $"{palaceIntroDuration + MatchIntroAnimationSeconds + MatchIntroPostDelaySeconds:F1} seconds.");
    }

    private bool SupportsMatchIntro()
    {
        // Old clients keep their original deal timing. Bots do not run a client.
        if (IsTutorial || Members == null || Members.Count != PLAYER_COUNT) return false;

        bool hasHuman = false;
        foreach (SessionMember member in Members)
        {
            if (member == null) return false;
            if (member.Type == MemberType.Bot) continue;
            if (member.Type != MemberType.Player) return false;

            hasHuman = true;
            if (member.InputFlexData == null ||
                member.InputFlexData[MatchIntroVersionInputKey].asIntDef(0) != MatchIntroVersion)
                return false;
        }

        return hasHuman;
    }

    private IEnumerator IE_WaitForOpeningDeal(float legacyDelay)
    {
        if (!matchIntroPending)
        {
            yield return IEWait(legacyDelay);
            yield break;
        }

        // Initial packet replay may already cover several seconds when the scene opens.
        // Start the intro only after ready packets from the loaded clients are replayed.
        while (!matchIntroStarted)
        {
            if (Time >= matchIntroReadyDeadline)
            {
                // A disconnected or missing client must not hold the opening forever.
                GameLog.LogWarning("[MatchIntro] Scene readiness timed out; releasing the opening wait.");
                BeginSharedMatchIntro();
                break;
            }
            yield return true;
        }

        // Both normal modes and Liars replace their initial delay with this deadline.
        // Never wait on a local Animator callback or skip this wait during replay.
        float deadline = matchIntroStartTime + palaceIntroDuration + MatchIntroAnimationSeconds + MatchIntroPostDelaySeconds;
        yield return IEWait(Mathf.Max(0f, deadline - Time));
        matchIntroPending = false;
    }
}
