using UnityEngine;
using UnityEngine.UI;
using Hokm.Clans;

// Opens a clan's details panel (ClanMenuView preview) from leaderboard rows.
public static class ClanPreviewOpener
{
    private static ClanMenuController controller;

    public static void Open(string clanId)
    {
        if (string.IsNullOrEmpty(clanId)) return;
        if (controller == null) controller = Object.FindAnyObjectByType<ClanMenuController>(FindObjectsInactive.Include);
        if (controller == null || controller.View == null)
        {
            GameLog.LogWarning("[ClanPreviewOpener] ClanMenuController/View not found.");
            return;
        }
        controller.View.OpenPreview(clanId);
    }

    // Adds one click listener that opens the clan returned by getClanId (no-op when it returns null).
    public static void Hook(Component source, System.Func<string> getClanId)
    {
        if (source == null) return;
        var button = source.GetComponent<Button>();
        if (button != null) button.onClick.AddListener(() => Open(getClanId()));
    }
}
