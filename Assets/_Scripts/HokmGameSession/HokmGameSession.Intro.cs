using System.Collections;
using Tetra;
using UnityEngine;

public partial class HokmGameSession
{
    public const string MatchIntroVersionInputKey = "MatchIntroVersion";
    public const int MatchIntroVersion = 2;
    public const float MatchIntroAnimationSeconds = 2.3f;
    public const float MatchIntroPostDelaySeconds = 0.5f;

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
    public bool HasMatchIntroStarted => matchIntroStarted;
    public float MatchIntroElapsed => matchIntroStarted ? Mathf.Max(0f, Time - matchIntroStartTime) : 0f;

    private void PrepareMatchIntro()
    {
        matchIntroEnabled = SupportsMatchIntro();
        matchIntroPending = matchIntroEnabled;
        matchIntroReadyDeadline = Time + MatchIntroReadyTimeoutSeconds;

        GameLog.Log(matchIntroEnabled
            ? "[MatchIntro] Enabled; waiting for human scene readiness. Bots do not need readiness."
            : "[MatchIntro] Skipped: tutorial, incomplete roster, or a human client with an older intro protocol.");

        if (matchIntroEnabled)
            CardInteraction.CanAllCardsInteract = false;
    }

    private void TrySendMatchIntroReady()
    {
        if (!matchIntroPending || matchIntroStarted || IsLoading || IsCatchingUp ||
            !TetraServer.IsConnected || MyPlayerIndex < 0 || MyPlayerIndex >= PLAYER_COUNT ||
            matchIntroReady[MyPlayerIndex] ||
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
        GameLog.Log($"[MatchIntro] Started at session time {Time:F2}; opening deal follows after 2.8 seconds.");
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
        float deadline = matchIntroStartTime + MatchIntroAnimationSeconds + MatchIntroPostDelaySeconds;
        yield return IEWait(Mathf.Max(0f, deadline - Time));
        matchIntroPending = false;
    }
}
