using UnityEngine;

namespace Tetra
{
    // GameSessionBase is partial in TetraSDK. Keeping this extension under
    // _Scripts lets Hokm budget the SDK loops without editing SDK files.
    public partial class GameSessionBase
    {
        protected bool IsSessionPlayback => IsLoading || Close || VideoMode || IsFinishedGame;

        // NetUpdate runs after Tetra applies packets due on this tick. Capture
        // only the current queue so later traffic cannot keep extending a wait.
        protected float BufferedSessionDelay => packetBuffer_base.Count == 0
            ? 0f
            : Mathf.Max(0f, packetBuffer_base[packetBuffer_base.Count - 1].serverTime - simulateTime);

        protected struct HokmCatchUpBudgetFrame
        {
            internal float OriginalRowServerTime;
            internal float EffectiveRowServerTime;
            internal float SimulationTimeBefore;
            internal float MaximumSimulationWindow;
            internal bool RowServerTimeWasClamped;

            public bool BacklogDetected;
            public bool BudgetWasApplied;
            public float InitialOuterBacklogSeconds;
            public float InitialSimulationBacklogSeconds;
        }

        protected struct HokmCatchUpBudgetResult
        {
            public int ProcessedSimulationTicks;
            public float RemainingOuterBacklogSeconds;
            public float RemainingSimulationBacklogSeconds;
        }

        protected HokmCatchUpBudgetFrame BeginHokmCatchUpBudget(
            int maxFixedStepsPerFrame,
            int maxSimulationTicksPerFrame,
            float catchUpThresholdSeconds)
        {
            maxFixedStepsPerFrame = Mathf.Max(1, maxFixedStepsPerFrame);
            maxSimulationTicksPerFrame = Mathf.Max(1, maxSimulationTicksPerFrame);
            catchUpThresholdSeconds = Mathf.Max(updateInterval, catchUpThresholdSeconds);

            float unityTimeNow = UnityEngine.Time.time;
            float simulationTargetDelay = Close ? 0f : updateInterval;

            HokmCatchUpBudgetFrame frame = new HokmCatchUpBudgetFrame
            {
                OriginalRowServerTime = RowServerTime,
                EffectiveRowServerTime = RowServerTime,
                SimulationTimeBefore = simulateTime,
                InitialOuterBacklogSeconds = Mathf.Max(0f, unityTimeNow - lastUpdated),
                InitialSimulationBacklogSeconds = Mathf.Max(
                    0f,
                    RowServerTime - simulationTargetDelay - simulateTime)
            };

            frame.BacklogDetected =
                frame.InitialOuterBacklogSeconds > catchUpThresholdSeconds ||
                frame.InitialSimulationBacklogSeconds > catchUpThresholdSeconds;

            // Prevent GameSessionBase.Update() from running every missed
            // fixed step in one render frame. This CPU budget is intentionally
            // independent from the much larger user-visible catch-up threshold.
            float maximumOuterWindow =
                Mathf.Max(0.5f, maxFixedStepsPerFrame - 0.5f) * updateInterval;

            float maximumSimulationWindow =
                Mathf.Max(0.5f, maxSimulationTicksPerFrame - 0.5f) * updateInterval;
            frame.MaximumSimulationWindow = maximumSimulationWindow;

            float budgetedOuterStart = unityTimeNow - maximumOuterWindow;
            bool outerBudgetRequired =
                frame.InitialOuterBacklogSeconds > maximumOuterWindow;
            bool simulationBudgetRequired =
                frame.InitialSimulationBacklogSeconds > maximumSimulationWindow;

            if (outerBudgetRequired)
            {
                lastUpdated = budgetedOuterStart;
                frame.BudgetWasApplied = true;
            }
            else if (simulationBudgetRequired && lastUpdated > budgetedOuterStart)
            {
                // During simulation catch-up, intentionally make exactly one
                // frame budget of fixed steps available. Without this, normal
                // rendering supplies roughly one step per frame and a large
                // backlog may never converge with live server time.
                lastUpdated = budgetedOuterStart;
                frame.BudgetWasApplied = true;
            }

            if (!IsSandboxMode)
            {
                // CustomFixedUpdate has its own unbounded simulation loop.
                // Temporarily expose only one frame's simulation budget to it.
                float maximumEffectiveRowServerTime =
                    simulateTime +
                    maximumSimulationWindow +
                    simulationTargetDelay;

                if (simulationBudgetRequired &&
                    RowServerTime > maximumEffectiveRowServerTime)
                {
                    RowServerTime = maximumEffectiveRowServerTime;
                    frame.EffectiveRowServerTime = maximumEffectiveRowServerTime;
                    frame.RowServerTimeWasClamped = true;
                    frame.BudgetWasApplied = true;

                    // Never let an interpolation target from an earlier frame
                    // bypass the newly applied simulation budget.
                    if (IntepolateGameTime > maximumEffectiveRowServerTime)
                    {
                        IntepolateGameTime = maximumEffectiveRowServerTime;
                    }
                }
            }

            return frame;
        }

        protected HokmCatchUpBudgetResult EndHokmCatchUpBudget(
            HokmCatchUpBudgetFrame frame)
        {
            if (frame.RowServerTimeWasClamped)
            {
                float rowServerTimeAfterUpdate = RowServerTime;

                // Normally the value is still the temporary clamp. If a newer
                // network time arrived during the update, preserve the newest.
                if (Mathf.Abs(rowServerTimeAfterUpdate - frame.EffectiveRowServerTime) < 0.0001f)
                {
                    RowServerTime = frame.OriginalRowServerTime;
                }
                else
                {
                    RowServerTime = Mathf.Max(
                        frame.OriginalRowServerTime,
                        rowServerTimeAfterUpdate);
                }
            }

            float simulationTargetDelay = Close ? 0f : updateInterval;
            // Tetra intentionally interpolates behind the server. Counting that
            // delay as replay work can keep timer expiry deferred indefinitely.
            // Never discount more than one frame's simulation budget.
            float interpolationDelay = Close || IsSandboxMode
                ? 0f
                : Mathf.Min(offsetTime, frame.MaximumSimulationWindow);
            float processedSimulationSeconds =
                Mathf.Max(0f, simulateTime - frame.SimulationTimeBefore);

            return new HokmCatchUpBudgetResult
            {
                ProcessedSimulationTicks = Mathf.Max(
                    0,
                    Mathf.RoundToInt(processedSimulationSeconds / updateInterval)),
                RemainingOuterBacklogSeconds = Mathf.Max(
                    0f,
                    UnityEngine.Time.time - lastUpdated),
                RemainingSimulationBacklogSeconds = Mathf.Max(
                    0f,
                    RowServerTime - simulationTargetDelay - simulateTime - interpolationDelay)
            };
        }
    }
}
