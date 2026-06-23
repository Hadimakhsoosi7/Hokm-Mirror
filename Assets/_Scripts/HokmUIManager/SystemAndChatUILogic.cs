using UnityEngine;
using Tetra;

public class SystemAndChatUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;

    public SystemAndChatUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        session.OnQuickChatReceived += HandleQuickChatReceived;
        TetraServer.OnDisconnect += HandleDisconnect;
        TetraServer.OnConnectToServer += HandleReconnect;

        if (ui.btnGiveUp != null)
            ui.btnGiveUp.onClick.AddListener(() => { if (ui.giveUpConfirmPanel != null) ui.giveUpConfirmPanel.SetActive(true); });

        if (ui.btnCancelGiveUp != null)
            ui.btnCancelGiveUp.onClick.AddListener(() => { if (ui.giveUpConfirmPanel != null) ui.giveUpConfirmPanel.SetActive(false); });

        if (ui.btnConfirmGiveUp != null)
            ui.btnConfirmGiveUp.onClick.AddListener(OnGiveUpConfirmed);
    }

    public void Dispose()
    {
        session.OnQuickChatReceived -= HandleQuickChatReceived;
        TetraServer.OnDisconnect -= HandleDisconnect;
        TetraServer.OnConnectToServer -= HandleReconnect;

        // 🟢 پاکسازی کامل دکمه‌ها
        if (ui.btnGiveUp != null) ui.btnGiveUp.onClick.RemoveAllListeners();
        if (ui.btnCancelGiveUp != null) ui.btnCancelGiveUp.onClick.RemoveAllListeners();
        if (ui.btnConfirmGiveUp != null) ui.btnConfirmGiveUp.onClick.RemoveAllListeners();
    }

    private void HandleDisconnect(Tetra.Core.DisconnectReason reason)
    {
        if (ui.reconnectingPanel != null) ui.reconnectingPanel.SetActive(true);
    }

    private void HandleReconnect()
    {
        if (ui.reconnectingPanel != null) ui.reconnectingPanel.SetActive(false);
    }

    private void HandleQuickChatReceived(int senderPlayerIndex, int messageId)
    {
        if (session.IsCatchingUp) return;
        int seatIndex = ui.ToSeatIndex(senderPlayerIndex);
        if (ui.chatDatabase != null && ui.chatBubbles != null && seatIndex >= 0 && seatIndex < ui.chatBubbles.Length)
        {
            if (ui.chatBubbles[seatIndex] != null)
            {
                string msgText = ui.chatDatabase.GetMessageText(messageId);
                ui.chatBubbles[seatIndex].ShowMessage(msgText);
            }
        }
    }

    private void OnGiveUpConfirmed()
    {
        if (ui.giveUpConfirmPanel != null) ui.giveUpConfirmPanel.SetActive(false);

        if (MatchmakingManager.CurrentMode != null && session != null)
        {
            session.RequestMatchReward(MatchmakingManager.CurrentMode, false, 0);
            Debug.Log("[UI] User clicked Give Up. Sent lose penalty request.");
        }

        session?.Giveup();

        // فقط و فقط همین یک خط! مستقیم میریم منو
        UnityEngine.SceneManagement.SceneManager.LoadScene(ui.mainMenuSceneName);
    }
}