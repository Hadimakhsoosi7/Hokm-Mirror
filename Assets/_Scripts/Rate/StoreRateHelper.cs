using UnityEngine;

public static class StoreRateHelper
{
    public static void OpenRatePage()
    {
        string packageName = Application.identifier;
        Application.OpenURL("myket://comment?id=" + packageName);
    }
}