using Hokm;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One bidding panel of a mode with an auction. Each panel lives in the game scene and
/// has its own instance of this class, which only acts on the auctions of that panel.
/// </summary>
public class BiddingUILogic
{
    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;
    private readonly GameObject panel;
    private readonly Button[] bidButtons;
    private readonly Button passButton;
    private readonly System.Func<IAuction, bool> isPanelAuction;

    public BiddingUILogic(
        HokmUIManager ui,
        HokmGameSession session,
        GameObject panel,
        Button[] bidButtons,
        Button passButton,
        System.Func<IAuction, bool> isPanelAuction)
    {
        this.ui = ui;
        this.session = session;
        this.panel = panel;
        this.bidButtons = bidButtons;
        this.passButton = passButton;
        this.isPanelAuction = isPanelAuction;
    }

    public void Initialize()
    {
        if (panel != null) panel.SetActive(false);

        if (bidButtons != null)
        {
            for (int i = 0; i < bidButtons.Length; i++)
            {
                if (bidButtons[i] == null) continue;

                int buttonIndex = i;
                bidButtons[i].onClick.AddListener(() => HandleBidButtonClicked(buttonIndex));
            }
        }

        if (passButton != null)
        {
            passButton.onClick.AddListener(() => session.RequestPlaceBid(Auction.PassBid));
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

    private bool IsPanelAuction(IAuction auction) => auction != null && isPanelAuction(auction);

    private void Refresh()
    {
        IAuction auction = session.CurrentAuction;
        bool showPanel = session.IsLocalBidTurn && IsPanelAuction(auction);

        if (panel == null)
        {
            if (showPanel) Debug.LogError("[BiddingUILogic] The bidding panel of this mode is not assigned on HokmUIManager.");
            return;
        }

        if (!showPanel)
        {
            panel.SetActive(false);
            return;
        }

        if (bidButtons != null)
        {
            if (GetButtonBid(auction, bidButtons.Length - 1) < auction.MaximumBid)
            {
                Debug.LogError($"[BiddingUILogic] {bidButtons.Length} bid buttons cannot reach bid {auction.MaximumBid}.");
            }

            for (int i = 0; i < bidButtons.Length; i++)
            {
                Button button = bidButtons[i];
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

        if (passButton != null) passButton.interactable = auction.CanPass;

        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
    }

    private void HandleBidPlaced(int playerIndex, int bid)
    {
        if (session.IsCatchingUp) return;

        IAuction auction = session.CurrentAuction;
        if (!IsPanelAuction(auction)) return;

        if (auction.IsComplete)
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
