using UnityEngine;

public partial class HokmGameSession
{
    private const float MinimumSafeCatchUpEnterThresholdSeconds = 1.5f;

    [Header("=== Catch-Up Budget (HOKM-002) ===")]
    [SerializeField, Min(1)] private int maxSdkFixedStepsPerFrame = 8;
    [SerializeField, Min(1)] private int maxSimulationTicksPerFrame = 8;
    [SerializeField, Min(MinimumSafeCatchUpEnterThresholdSeconds)]
    private float catchUpEnterThresholdSeconds = MinimumSafeCatchUpEnterThresholdSeconds;
    [SerializeField, Min(0.02f)] private float catchUpExitThresholdSeconds = 0.08f;
    [SerializeField, Min(1)] private int stableFramesBeforeCatchUpExit = 3;
    [SerializeField, Min(0.1f)] private float minimumCatchUpHoldSeconds = 0.75f;
    [SerializeField, Min(0.25f)] private float catchUpTelemetryInterval = 2f;
    [SerializeField, Min(0.5f)] private float budgetWarningInterval = 5f;

    private bool budgetCatchUpActive;
    private bool budgetWorkDetectedThisFrame;
    private int stableCatchUpFrames;
    private float catchUpStartedRealtime;
    private float nextCatchUpTelemetryRealtime;
    private float peakCatchUpBacklogSeconds;
    private float nextBudgetWarningRealtime;

    public float CatchUpBacklogSeconds { get; private set; }
    public int LastCatchUpProcessedTicks { get; private set; }

    public override void Update()
    {
        float safeEnterThreshold = Mathf.Max(
            MinimumSafeCatchUpEnterThresholdSeconds,
            catchUpEnterThresholdSeconds);

        // Enter before replay, but judge recovery only after this frame's ticks.
        // A normal incoming packet can exceed the exit threshold on every frame.
        HokmCatchUpBudgetFrame frame = BeginHokmCatchUpBudget(
            maxSdkFixedStepsPerFrame,
            maxSimulationTicksPerFrame,
            safeEnterThreshold);

        if (frame.BacklogDetected)
        {
            MarkBudgetCatchUpWork(
                Mathf.Max(
                    frame.InitialOuterBacklogSeconds,
                    frame.InitialSimulationBacklogSeconds));
        }

        float updateStartedRealtime = UnityEngine.Time.realtimeSinceStartup;
        HokmCatchUpBudgetResult result = default(HokmCatchUpBudgetResult);

        try
        {
            base.Update();
        }
        finally
        {
            result = EndHokmCatchUpBudget(frame);
        }

        // This is the exact number of Hokm NetUpdate calls made by the SDK in
        // this render frame; using elapsed float time can round 8 ticks to 9.
        LastCatchUpProcessedTicks = netUpdatesThisFrame;
        CatchUpBacklogSeconds = Mathf.Max(
            result.RemainingOuterBacklogSeconds,
            result.RemainingSimulationBacklogSeconds);

        if (LastCatchUpProcessedTicks > maxSimulationTicksPerFrame &&
            UnityEngine.Time.realtimeSinceStartup >= nextBudgetWarningRealtime)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GameLog.LogWarning(
                $"[HOKM-002][CatchUp] Simulation budget exceeded: " +
                $"processed={LastCatchUpProcessedTicks}, " +
                $"limit={maxSimulationTicksPerFrame}.");
#endif
            nextBudgetWarningRealtime =
                UnityEngine.Time.realtimeSinceStartup + budgetWarningInterval;
        }

        if (budgetCatchUpActive &&
            (IsLoading || CatchUpBacklogSeconds > catchUpExitThresholdSeconds))
        {
            MarkBudgetCatchUpWork(CatchUpBacklogSeconds);
        }

        if (budgetCatchUpActive &&
            UnityEngine.Time.realtimeSinceStartup >= nextCatchUpTelemetryRealtime)
        {
            float updateMilliseconds =
                (UnityEngine.Time.realtimeSinceStartup - updateStartedRealtime) * 1000f;

            GameLog.Log(
                $"[HOKM-002][CatchUp] Remaining={CatchUpBacklogSeconds:F2}s, " +
                $"ProcessedTicks={LastCatchUpProcessedTicks}, " +
                $"UpdateCost={updateMilliseconds:F2}ms.");

            nextCatchUpTelemetryRealtime =
                UnityEngine.Time.realtimeSinceStartup + catchUpTelemetryInterval;
        }
    }

    private void MarkBudgetCatchUpWork(float backlogSeconds)
    {
        budgetWorkDetectedThisFrame = true;
        stableCatchUpFrames = 0;
        peakCatchUpBacklogSeconds = Mathf.Max(
            peakCatchUpBacklogSeconds,
            backlogSeconds);

        if (budgetCatchUpActive) return;

        budgetCatchUpActive = true;
        catchUpStartedRealtime = UnityEngine.Time.realtimeSinceStartup;
        nextCatchUpTelemetryRealtime = catchUpStartedRealtime;
        peakCatchUpBacklogSeconds = backlogSeconds;

        EnterCatchUpMode(
            $"budget backlog={backlogSeconds:F2}s, " +
            $"maxTicksPerFrame={maxSimulationTicksPerFrame}");
    }

    private bool ShouldKeepBudgetCatchUpActive()
    {
        if (!budgetCatchUpActive)
        {
            budgetWorkDetectedThisFrame = false;
            return false;
        }

        if (budgetWorkDetectedThisFrame ||
            CatchUpBacklogSeconds > catchUpExitThresholdSeconds)
        {
            stableCatchUpFrames = 0;
            budgetWorkDetectedThisFrame = false;
            return true;
        }

        if (UnityEngine.Time.realtimeSinceStartup - catchUpStartedRealtime <
            minimumCatchUpHoldSeconds)
        {
            budgetWorkDetectedThisFrame = false;
            return true;
        }

        stableCatchUpFrames++;
        budgetWorkDetectedThisFrame = false;

        if (stableCatchUpFrames < stableFramesBeforeCatchUpExit)
        {
            return true;
        }

        budgetCatchUpActive = false;

        GameLog.Log(
            $"[HOKM-002][CatchUp] Completed in " +
            $"{UnityEngine.Time.realtimeSinceStartup - catchUpStartedRealtime:F2}s. " +
            $"PeakBacklog={peakCatchUpBacklogSeconds:F2}s.");

        peakCatchUpBacklogSeconds = 0f;
        return false;
    }
}
