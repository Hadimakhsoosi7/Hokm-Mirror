using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProgressManager
{
    public static event Action<int> OnXpChanged;
    public static event Action<int> OnTrophyChanged;

    public static bool IsInitialized { get; private set; }

    public static int XP => TetraServer.ClientFlexData["Progress"]["XP"].asIntDef(0);
    public static int Trophy => TetraServer.ClientFlexData["Progress"]["Trophy"].asIntDef(0);

    public static void Init()
    {
        if (IsInitialized) return;

        TetraServer.ClientFlexData["Progress"].OnChange -= HandleProgressChange;
        TetraServer.ClientFlexData["Progress"].OnChange += HandleProgressChange;

        IsInitialized = true;
        Debug.Log("[ProgressManager] Initialized and listening to Progress changes.");
    }

    private static void HandleProgressChange(string key, object value, FlexData fd)
    {
        if (key == "XP")
        {
            OnXpChanged?.Invoke(fd.asInt);
        }
        else if (key == "Trophy")
        {
            OnTrophyChanged?.Invoke(fd.asInt);
        }
    }

    public static void Refresh(Action onComplete = null)
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            OnXpChanged?.Invoke(XP);
            OnTrophyChanged?.Invoke(Trophy);
            onComplete?.Invoke();
        });
    }
}