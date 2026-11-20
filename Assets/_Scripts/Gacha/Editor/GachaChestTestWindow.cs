using Tetra;
using UnityEditor;
using UnityEngine;

public sealed class GachaChestTestWindow : EditorWindow
{
    private static readonly string[] Types = { "Wooden", "Silver", "Golden", "Magical" };
    private static readonly string[] Labels = { "Wooden", "Silver", "Golden", "Magical" };
    private int selected;
    private bool readyImmediately = false;
    private string status = "";

    [MenuItem("Tools/Hokmbaz/Gacha Chest Test")]
    private static void Open() { GetWindow<GachaChestTestWindow>("Gacha Chest Test"); }

    private void OnInspectorUpdate() { Repaint(); }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Grants real chests and rewards. Only test accounts authorized by the server can use this tool.", MessageType.Info);
        bool online = EditorApplication.isPlaying && TetraServer.IsOnline;
        if (!online)
        {
            EditorGUILayout.HelpBox("Enter Play Mode and sign in with your test account.", MessageType.Warning);
            return;
        }

        string account = TetraServer.AccountId;
        EditorGUILayout.LabelField("Account ID", account);
        if (GUILayout.Button("Copy Test Account ID")) EditorGUIUtility.systemCopyBuffer = account;
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Manager > GachaInventory\nTestChestEnabled = true\nTestChestAccountIds = the Account ID above\nSet TestChestEnabled to false when testing is complete.", MessageType.None);

        selected = EditorGUILayout.Popup("Chest Type", selected, Labels);
        readyImmediately = EditorGUILayout.Toggle("Ready Immediately", readyImmediately);
        EditorGUILayout.HelpBox("Does not advance the chest cycle or replace occupied slots. Disable Ready Immediately to test the normal unlock timer.", MessageType.None);

        using (new EditorGUI.DisabledScope(GachaService.IsBusy))
        {
            if (GUILayout.Button("Refresh Gacha State"))
                GachaService.Refresh(_ => SetStatus("State refreshed."), ShowError);
        }
        using (new EditorGUI.DisabledScope(!GachaService.IsReady || GachaService.IsBusy || GachaService.HasPendingOperation))
        {
            if (GUILayout.Button("Grant Test Chest to This Account"))
            {
                SetStatus("Requesting chest...");
                GachaService.GrantTestChest(Types[selected], readyImmediately,
                    result => SetStatus("Chest added to slot " + ((int)result["Slot"] + 1) + ". Select it in the game menu."), ShowError);
            }
        }
        if (GachaService.HasPendingOperation)
        {
            EditorGUILayout.HelpBox("The previous request has an unknown outcome. Retry the same request to avoid granting a duplicate.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(GachaService.IsBusy))
                if (GUILayout.Button("Retry Pending Request"))
                    GachaService.RetryPending(_ => SetStatus("Pending request checked. Check your chest slots."), ShowError);
        }
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
    }

    private void SetStatus(string message) { if (this) { status = message; Repaint(); } }
    private void ShowError(string code)
    {
        switch (code)
        {
            case "TestChestDisabled": SetStatus("Test chests are disabled on the server, or the updated server code is not installed."); break;
            case "TestChestForbidden": SetStatus("This Account ID is not in the server TestChestAccountIds list."); break;
            case "ChestSlotsFull": SetStatus("All four slots are occupied. Open a chest first."); break;
            default: SetStatus("Request failed: " + code); break;
        }
    }
}
