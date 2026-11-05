using Hokm;
using TMPro;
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

                int buttonIndex = i;
                ui.bidButtons[i].onClick.AddListener(() => HandleBidButtonClicked(buttonIndex));
            }
        }

        if (ui.btnBidPass != null)
        {
            ui.btnBidPass.onClick.AddListener(() => session.RequestPlaceBid(Auction.PassBid));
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

    // Buttons are bound before the session knows its mode, so the value is read on click.
    private void HandleBidButtonClicked(int buttonIndex)
    {
        IAuction auction = session.CurrentAuction;
        if (auction != null) session.RequestPlaceBid(GetButtonBid(auction, buttonIndex));
    }

    private static int GetButtonBid(IAuction auction, int buttonIndex)
    {
        return auction.FirstBid + buttonIndex * auction.BidStep;
    }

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
            if (GetButtonBid(auction, ui.bidButtons.Length - 1) < auction.MaximumBid)
            {
                Debug.LogError($"[BiddingUILogic] {ui.bidButtons.Length} bid buttons cannot reach bid {auction.MaximumBid}.");
            }

            for (int i = 0; i < ui.bidButtons.Length; i++)
            {
                Button button = ui.bidButtons[i];
                if (button == null) continue;

                int bid = GetButtonBid(auction, i);
                bool isModeBid = bid <= auction.MaximumBid;

                button.gameObject.SetActive(isModeBid);
                if (!isModeBid) continue;

                button.interactable = auction.IsLegalBid(bid);

                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = bid.ToString();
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
            ui.ShowBidToast(ui.GetPlayerNickname(auction.WinnerIndex), $"با خواندن {auction.WinningBid} حاکم شد");
            return;
        }

        ui.ShowBidToast(
            ui.GetPlayerNickname(playerIndex),
            bid == Auction.PassBid ? "پاس" : bid.ToString());
    }
}
