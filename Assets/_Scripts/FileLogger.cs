using System;
using System.IO;
using UnityEngine;

public static class FileLogger
{
    private static string logPath;

    static FileLogger()
    {
        logPath = Path.Combine(Application.persistentDataPath, "shop_debug.txt");
    }

    public static void Log(string message)
    {
        string logLine = $"[{DateTime.Now:HH:mm:ss}] {message}\n";

        try
        {
            File.AppendAllText(logPath, logLine);
            GameLog.Log($"[FileLogger] {message}");
        }
        catch (Exception e)
        {
            Debug.LogError($"FileLogger failed: {e.Message}");
        }
    }

    public static string GetLogPath()
    {
        return logPath;
    }

    public static void ClearLog()
    {
        try
        {
            File.WriteAllText(logPath, "=== Shop Debug Log ===\n");
        }
        catch (Exception e) { GameLog.LogWarning("[FileLogger] clear failed: " + e.Message); }
    }
}