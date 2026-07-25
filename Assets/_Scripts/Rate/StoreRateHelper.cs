using UnityEngine;

public static class StoreRateHelper
{
    public static void OpenRatePage()
    {
        string packageName = Application.identifier;
        Application.OpenURL("market://details?id=" + packageName);

        Debug.Log($"[StoreRateHelper] OpenRatePage called from Main branch for package: {packageName}");
    }
}