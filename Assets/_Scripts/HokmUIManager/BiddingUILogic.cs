using System.Collections.Generic;
using Hokm;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bidding panel of modes with an auction. It is built at runtime so Hokm scenes
/// need no new references; a designed prefab can replace BuildPanel later.
/// </summary>
public class BiddingUILogic
{
    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;
    private readonly Dictionary<int, Button> bidButtons = new Dictionary<int, Button>();
    private GameObject panel;
    private Button passButton;

    public BiddingUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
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
        if (!session.IsLocalBidTurn)
        {
            if (panel != null) panel.SetActive(false);
            return;
        }

        if (panel == null) BuildPanel();

        IAuction auction = session.CurrentAuction;
        foreach (KeyValuePair<int, Button> entry in bidButtons)
        {
            entry.Value.interactable = entry.Key >= auction.MinimumBid && entry.Key <= auction.MaximumBid;
        }

        passButton.interactable = auction.CanPass;
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
    }

    private void HandleBidPlaced(int playerIndex, int bid)
    {
        if (session.IsCatchingUp) return;

        string playerName = ui.GetPlayerNickname(playerIndex);
        IAuction auction = session.CurrentAuction;

        if (auction != null && auction.IsComplete)
        {
            ui.ShowToastMessage($"{playerName} با {auction.WinningBid} دست حاکم شد");
            return;
        }

        ui.ShowToastMessage(bid == TarneebRules.PassBid
            ? $"{playerName}: پاس"
            : $"{playerName}: {bid}");
    }

    private void BuildPanel()
    {
        Transform parent = ui.trumpSelectionPanel != null ? ui.trumpSelectionPanel.transform.parent : ui.transform;

        panel = new GameObject("BidPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(860f, 420f);

        TMP_Text title = CreateLabel(panel.transform, "چند دست می‌خوانی؟");
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.offsetMin = new Vector2(0f, -100f);
        titleRect.offsetMax = Vector2.zero;

        GameObject grid = new GameObject("Buttons", typeof(RectTransform), typeof(GridLayoutGroup));
        grid.transform.SetParent(panel.transform, false);

        RectTransform gridRect = grid.GetComponent<RectTransform>();
        gridRect.anchorMin = Vector2.zero;
        gridRect.anchorMax = Vector2.one;
        gridRect.offsetMin = new Vector2(20f, 20f);
        gridRect.offsetMax = new Vector2(-20f, -110f);

        GridLayoutGroup layout = grid.GetComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(190f, 125f);
        layout.spacing = new Vector2(16f, 16f);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 4;

        for (int bid = TarneebRules.MinimumBidValue; bid <= TarneebRules.MaximumBidValue; bid++)
        {
            bidButtons[bid] = CreateButton(grid.transform, bid.ToString(), bid, new Color(0.13f, 0.45f, 0.3f));
        }

        passButton = CreateButton(grid.transform, "پاس", TarneebRules.PassBid, new Color(0.45f, 0.18f, 0.18f));
    }

    private Button CreateButton(Transform parent, string text, int bid, Color color)
    {
        GameObject buttonObject = new GameObject("Bid_" + bid, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        Image image = buttonObject.GetComponent<Image>();
        image.color = color;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => session.RequestPlaceBid(bid));

        TMP_Text label = CreateLabel(buttonObject.transform, text);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;

        return button;
    }

    private TMP_Text CreateLabel(Transform parent, string text)
    {
        // Cloning an existing scene label keeps its Persian font and RTL shaping.
        TextMeshProUGUI template = ui.waitingHakemNameText;
        TextMeshProUGUI label = template != null
            ? Object.Instantiate(template, parent, false)
            : new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();

        if (template == null) label.transform.SetParent(parent, false);

        label.gameObject.SetActive(true);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.color = Color.white;
        label.enableAutoSizing = true;
        label.fontSizeMin = 24f;
        label.fontSizeMax = 56f;
        label.text = text;
        return label;
    }
}
