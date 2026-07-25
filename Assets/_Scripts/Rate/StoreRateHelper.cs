using UnityEngine;

public static class StoreRateHelper
{
    public static void OpenRatePage()
    {
        string packageName = Application.identifier;
        Application.OpenURL("bazaar://details?id=" + packageName);
    }
}