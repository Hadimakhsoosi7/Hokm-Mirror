using Hokm;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bidding panel of modes with an auction. The panel lives in the game scene
/// and is wired through HokmUIManager; this class only drives its behaviour.
/// </summary>
public class BiddingUILogic
{
    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;

    public BiddingUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        if (ui.bidPanel != null) ui.bidPanel.SetActive(false);

        if (ui.bidButtons != null)
        {
            for (int i = 0; i < ui.bidButtons.Length; i++)
            {
                if (ui.bidButtons[i] == null) continue;

                int bid = TarneebRules.MinimumBidValue + i;
                ui.bidButtons[i].onClick.AddListener(() => session.RequestPlaceBid(bid));
            }
        }

        if (ui.btnBidPass != null)
        {
            ui.btnBidPass.onClick.AddListener(() => session.RequestPlaceBid(TarneebRules.PassBid));
        }

        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnTurnChanged += HandleTurnChanged;
        session.OnBiddingChanged += Refresh;
        session.OnCatchupCompletedEvent += Refresh;
        session.OnBidPlaced += HandleBidPlaced;
    }

    public void Dispose()
    {
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnTurnChanged -= HandleTurnChanged;
        session.OnBiddingChanged -= Refresh;
        session.OnCatchupCompletedEvent -= Refresh;
        session.OnBidPlaced -= HandleBidPlaced;
    }

    private void HandlePhaseChanged(GamePhase phase) => Refresh();

    private void HandleTurnChanged(int playerIndex) => Refresh();

    private void Refresh()
    {
        if (ui.bidPanel == null)
        {
            if (session.IsLocalBidTurn) Debug.LogError("[BiddingUILogic] bidPanel is not assigned on HokmUIManager.");
            return;
        }

        if (!session.IsLocalBidTurn)
        {
            ui.bidPanel.SetActive(false);
            return;
        }

        IAuction auction = session.CurrentAuction;

        if (ui.bidButtons != null)
        {
            for (int i = 0; i < ui.bidButtons.Length; i++)
            {
                if (ui.bidButtons[i] == null) continue;

                int bid = TarneebRules.MinimumBidValue + i;
                ui.bidButtons[i].interactable = bid >= auction.MinimumBid && bid <= auction.MaximumBid;
            }
        }

        if (ui.btnBidPass != null) ui.btnBidPass.interactable = auction.CanPass;

        ui.bidPanel.transform.SetAsLastSibling();
        ui.bidPanel.SetActive(true);
    }

    private void HandleBidPlaced(int playerIndex, int bid)
    {
        if (session.IsCatchingUp) return;

        IAuction auction = session.CurrentAuction;

        if (auction != null && auction.IsComplete)
        {
            // The last bidder is often not the winner: everyone else may have just passed.
            ui.ShowBidToast(ui.GetPlayerNickname(auction.WinnerIndex), $"با {auction.WinningBid} دست حاکم شد");
            return;
        }

        ui.ShowBidToast(
            ui.GetPlayerNickname(playerIndex),
            bid == TarneebRules.PassBid ? "پاس" : bid.ToString());
    }
}
