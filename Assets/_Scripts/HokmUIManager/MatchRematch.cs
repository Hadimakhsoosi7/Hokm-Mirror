using System;
using System.Collections;
using System.Collections.Generic;
using Hokm;
using Tetra;
using Tetra.Core;
using Tetra.Voice;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Play again" on the result screen: searches for a new match on the same table without leaving
/// the game scene. The prefab carries a copy of the menu's matchmaking panel.
/// </summary>
public sealed class MatchRematch : MonoBehaviour
{
    private const string ResourcePath = "MatchRematch/MatchRematch";
    private const string LoginSceneName = "LoginScene";
    private const float FinishTimeout = 3f;
    private const float RefreshTimeout = 3f;

    [SerializeField] private MatchmakingManager matchmaking;
    [SerializeField] private Sprite buttonSprite;

    private readonly List<Button> buttons = new List<Button>();
    private HokmUIManager ui;
    private bool preparing;

    public Sprite ButtonSprite => buttonSprite;

    /// <summary>Creates the hidden search panel. It loads the table prices right away.</summary>
    public static MatchRematch Create(HokmUIManager ui, Action exitToMenu)
    {
        var prefab = Resources.Load<MatchRematch>(ResourcePath);
        if (prefab == null || ui.winPanel == null) return null;

        MatchRematch rematch = Instantiate(prefab, ui.winPanel.transform.parent, false);
        rematch.ui = ui;
        rematch.matchmaking.ShopUnavailable = exitToMenu;
        // Above the result screen, below the reconnecting panel.
        if (ui.reconnectingPanel != null && ui.reconnectingPanel.transform.parent == rematch.transform.parent)
            rematch.transform.SetSiblingIndex(ui.reconnectingPanel.transform.GetSiblingIndex());
        return rematch;
    }

    public void Bind(Button button)
    {
        // The scene button is a copy of the chat button and still carries its click event.
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(Request);
        if (!buttons.Contains(button)) buttons.Add(button);
    }

    private void OnEnable() => TetraServer.OnDisconnect += HandleDisconnect;
    private void OnDisable() => TetraServer.OnDisconnect -= HandleDisconnect;

    private void Request()
    {
        if (preparing || matchmaking.isMatching) return;
        StartCoroutine(PrepareAndSearch());
    }

    private IEnumerator PrepareAndSearch()
    {
        SetPreparing(true);
        LeaveMatchChat();

        // The server must close the finished match before it is replaced.
        float deadline = Time.realtimeSinceStartup + FinishTimeout;
        while (TetraServer.HasGameSession && Time.realtimeSinceStartup < deadline) yield return null;

        if (TetraServer.IsConnected)
        {
            // The entry cost is checked against the balance after this match's reward.
            bool refreshed = false;
            CurrencyManager.Refresh(() => refreshed = true);
            deadline = Time.realtimeSinceStartup + RefreshTimeout;
            while (!refreshed && Time.realtimeSinceStartup < deadline) yield return null;
        }

        SetPreparing(false);
        GameModeConfig table = FindTable();
        if (!TetraServer.IsConnected || table == null)
        {
            ui.ShowToastMessage("خطا در ارتباط با سرور");
            yield break;
        }
        matchmaking.StartMatchmaking(table);
    }

    private static GameModeConfig FindTable()
    {
        string modeName = PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty);
        GameModeConfig table = TableConfigManager.LoadedModes?.Find(mode => mode != null && mode.modeName == modeName);
        if (table != null) return table;
        GameModeConfig current = MatchmakingManager.CurrentMode;
        return current != null && current.modeName == modeName ? current : null;
    }

    // The voice timer ends in a return to the menu, so it must not run during a search.
    private static void LeaveMatchChat()
    {
        if (ChatRoomUI.Instance != null) ChatRoomUI.Instance.CloseChatUI();
        VoiceChatManager voice = VoiceChatManager.Instance;
        if (voice != null && voice.CurrentState != VoiceConnectionState.Disconnected) voice.Disconnect();
    }

    private void SetPreparing(bool value)
    {
        preparing = value;
        foreach (Button button in buttons)
            if (button != null) button.interactable = !value;
    }

    // Same as losing the connection in the menu: the login scene also resumes a match found meanwhile.
    private void HandleDisconnect(DisconnectReason reason)
    {
        if (!matchmaking.isMatching || TetraServer.HasGameSession || AccountLoginRecoveryUI.IsSwitchingAccount) return;
        SceneManager.LoadScene(LoginSceneName);
    }
}
