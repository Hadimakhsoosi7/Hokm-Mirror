using System.Diagnostics;
using Object = UnityEngine.Object;

/// <summary>
/// Info and warning logs that exist only in the Editor, development builds and diagnostics builds.
/// In a release build the compiler removes every call, including its arguments.
/// Errors and exceptions keep using UnityEngine.Debug so they always reach the log.
/// </summary>
public static class GameLog
{
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("HOKMBAZ_DIAGNOSTICS")]
    public static void Log(object message) => UnityEngine.Debug.Log(message);

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("HOKMBAZ_DIAGNOSTICS")]
    public static void Log(object message, Object context) => UnityEngine.Debug.Log(message, context);

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("HOKMBAZ_DIAGNOSTICS")]
    public static void LogWarning(object message) => UnityEngine.Debug.LogWarning(message);

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("HOKMBAZ_DIAGNOSTICS")]
    public static void LogWarning(object message, Object context) => UnityEngine.Debug.LogWarning(message, context);
}
