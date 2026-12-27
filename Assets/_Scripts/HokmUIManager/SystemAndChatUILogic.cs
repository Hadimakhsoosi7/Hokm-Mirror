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

        string msgText = ui.chatDatabase != null ? ui.chatDatabase.GetMessageText(messageId) : "...";

        if (senderPlayerIndex == session.MyPlayerIndex && !session.IsTutorial && ui.chatDatabase != null)
            PlayerEngagementAnalytics.Interaction(msgText == "...", messageId, false);

        if (msgText != "...")
        {
            if (ui.chatBubbles != null && seatIndex >= 0 && seatIndex < ui.chatBubbles.Length)
            {
                if (ui.chatBubbles[seatIndex] != null)
                {
                    ui.chatBubbles[seatIndex].ShowMessage(msgText);
                }
            }
        }
        else if (ui.stickerDatabase != null)
        {
            if (ui.stickerDatabase.IsStaticSticker(messageId))
            {
                if (ui.stickerDatabase.TryGetStaticStickerUV(messageId, out Rect uvRect))
                {
                    if (ui.stickerBubbles != null && seatIndex >= 0 && seatIndex < ui.stickerBubbles.Length)
                    {
                        if (ui.stickerBubbles[seatIndex] != null)
                        {
                            ui.stickerBubbles[seatIndex].ShowStaticSticker(ui.stickerDatabase.staticStickersAtlas, uvRect);
                        }
                    }
                }
            }
            else
            {
                Texture2D stickerTex = ui.stickerDatabase.GetStickerTexture(messageId);

                if (stickerTex != null)
                {
                    if (ui.stickerBubbles != null && seatIndex >= 0 && seatIndex < ui.stickerBubbles.Length)
                    {
                        if (ui.stickerBubbles[seatIndex] != null)
                        {
                            ui.stickerBubbles[seatIndex].ShowAnimatedSticker(stickerTex);
                        }
                    }
                }
            }
        }
    }

    private void OnGiveUpConfirmed()
    {
        if (session != null && !session.IsTutorial)
            AnalyticsManager.Track("match_surrender", new { schema_v = 2, mode = session.PeekModeName,
                phase = session.CurrentPhase switch
                {
                    Hokm.GamePhase.Playing or Hokm.GamePhase.LiarsPlaying => "play",
                    Hokm.GamePhase.ChoosingTrump => "trump",
                    Hokm.GamePhase.Bidding => "bid",
                    Hokm.GamePhase.ExchangingKitty => "kitty",
                    Hokm.GamePhase.DealingFirstFive or Hokm.GamePhase.DealingRemaining => "deal",
                    Hokm.GamePhase.WaitingForPlayers => "waiting",
                    Hokm.GamePhase.LiarsShowdown or Hokm.GamePhase.RoundOver or Hokm.GamePhase.MatchOver => "result",
                    _ => "unknown"
                }, exit_kind = "surrender" });
        GameLog.Log("[ExitTrace] Give-up confirmed");
        if (ui.giveUpConfirmPanel != null) ui.giveUpConfirmPanel.SetActive(false);

        bool isFriendlyMatch = PlayerPrefs.GetString(Hokm.HokmMatchConfig.ActiveModePrefKey, "") == "Friendly";

        if (isFriendlyMatch)
        {
            // --- منطق تسلیم در بازی دوستانه ---
            var friendlyMatchEntity = TetraServer.EntityManager.GetEntity(ServerEntities.FriendlyMatch, ServerEntities.Manager);
            if (friendlyMatchEntity != null)
            {
                // 🟢 اسم دقیق متد سرور شما اینجا قرار گرفت
                friendlyMatchEntity.RPC("ClearActiveRoomCode", (callback) =>
                {
                    GameLog.Log("وضعیت میز دوستانه از پروفایل شما پاک شد.");
                });
            }

            session?.Giveup();
        }
        else
        {
            // --- منطق تسلیم در بازی معمولی ---
            if (MatchmakingManager.CurrentMode != null && session != null)
            {
                session.RequestMatchReward(MatchmakingManager.CurrentMode, false, 0);
            }

            session?.Giveup();
        }

        // بازگشت به منوی اصلی
        GameLog.Log("[ExitTrace] Give-up completed; loading " + ui.mainMenuSceneName);
        UnityEngine.SceneManagement.SceneManager.LoadScene(ui.mainMenuSceneName);
        GameLog.Log("[ExitTrace] Give-up LoadScene returned");
    }
}
