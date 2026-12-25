using System.Collections;
using Tetra;
using UnityEngine;

public partial class HokmGameSession
{
    public const string MatchIntroVersionInputKey = "MatchIntroVersion";
    public const int MatchIntroVersion = 2;
    public const float MatchIntroAnimationSeconds = 2.3f;
    public const float MatchIntroPostDelaySeconds = 0.5f;

    // Friendly tables where every human understands this protocol open with a zoom into the host's palace.
    public const string PalaceIntroVersionInputKey = "PalaceIntroVersion";
    public const int PalaceIntroVersion = 1;
    public const string FriendlyHostInputKey = "FriendlyHost";
    public const float PalaceIntroSeconds = 3.2f;
    private const float PalaceLoadGraceSeconds = 4f;

    private float palaceIntroLead;
    private bool palaceViewReady;
    private float palaceViewDeadline;

    /// <summary>True once the member list has decided whether this table shows a palace.</summary>
    public bool IsPalaceTableResolved { get; private set; }
    public string PalaceHostAccountId { get; private set; }
    public bool HasPalaceIntro => palaceIntroLead > 0f;
    /// <summary>Seconds into the palace zoom, or negative before the shared start.</summary>
    public float PalaceIntroElapsed => matchIntroStarted ? Mathf.Max(0f, Time - matchIntroStartTime) : -1f;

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
    // The badges follow the palace zoom when there is one.
    public bool HasMatchIntroStarted => matchIntroStarted && Time >= matchIntroStartTime + palaceIntroLead;
    public float MatchIntroElapsed =>
        matchIntroStarted ? Mathf.Max(0f, Time - matchIntroStartTime - palaceIntroLead) : 0f;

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

    // Decided only from the shared member inputs, so every client waits for exactly the same time.
    private void PreparePalaceIntro()
    {
        PalaceHostAccountId = null;
        bool allSupport = true;
        if (!IsTutorial && Members != null)
            foreach (SessionMember member in Members)
            {
                if (member == null || member.Type != MemberType.Player) continue;
                if (member.InputFlexData == null) { allSupport = false; continue; }
                if (member.InputFlexData[PalaceIntroVersionInputKey].asIntDef(0) != PalaceIntroVersion) allSupport = false;
                if (PalaceHostAccountId == null && member.InputFlexData[FriendlyHostInputKey].asIntDef(0) == 1)
                    PalaceHostAccountId = member.AccountId;
            }

        if (string.IsNullOrEmpty(PalaceHostAccountId)) PalaceHostAccountId = null;
        palaceIntroLead = matchIntroEnabled && allSupport && PalaceHostAccountId != null ? PalaceIntroSeconds : 0f;
        palaceViewReady = palaceIntroLead <= 0f;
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
            $"{palaceIntroLead + MatchIntroAnimationSeconds + MatchIntroPostDelaySeconds:F1} seconds.");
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
        float deadline = matchIntroStartTime + palaceIntroLead + MatchIntroAnimationSeconds + MatchIntroPostDelaySeconds;
        yield return IEWait(Mathf.Max(0f, deadline - Time));
        matchIntroPending = false;
    }
}
