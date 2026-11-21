using System;
using UnityEngine;

public static class ServerClock
{
    private static DateTime anchorUtc;
    private static double anchorRealtime;

    public static void Anchor(DateTime serverUtc)
    {
        anchorUtc = serverUtc;
        anchorRealtime = Time.realtimeSinceStartupAsDouble;
    }

    public static bool TryGetUtcNow(out DateTime nowUtc)
    {
        nowUtc = anchorUtc == default
            ? default
            : anchorUtc.AddSeconds(Time.realtimeSinceStartupAsDouble - anchorRealtime);
        return anchorUtc != default;
    }
}
