using System.Collections.Generic;
using Hokm;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shelem middle-cards panel: the Hakem picks the cards to set aside from a grid of the
/// whole hand. The hand fan behind it stays out of the selection, so its input code is untouched.
/// </summary>
public class ShelemKittyUILogic
{
    private const float SelectedRise = 22f;

    private static readonly Color SelectedColor = new Color(1f, 0.85f, 0.35f, 1f);

    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;
    private readonly List<Card> shownCards = new List<Card>();
    private readonly HashSet<int> selectedCardIds = new HashSet<int>();
    private Vector2[] restPositions;

    public ShelemKittyUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        if (ui.shelemKittyPanel != null) ui.shelemKittyPanel.SetActive(false);
        if (ui.shelemKittyWaitingPanel != null) ui.shelemKittyWaitingPanel.SetActive(false);

        if (ui.shelemKittyCardButtons != null)
        {
            restPositions = new Vector2[ui.shelemKittyCardButtons.Length];

            for (int i = 0; i < ui.shelemKittyCardButtons.Length; i++)
            {
                Button button = ui.shelemKittyCardButtons[i];
                if (button == null) continue;

                restPositions[i] = ((RectTransform)button.transform).anchoredPosition;

                int buttonIndex = i;
                button.onClick.AddListener(() => HandleCardClicked(buttonIndex));
            }
        }

        if (ui.btnShelemKittyConfirm != null) ui.btnShelemKittyConfirm.onClick.AddListener(HandleConfirmClicked);

        session.OnKittyChanged += Refresh;
        session.OnKittyDiscarded += HandleKittyDiscarded;
        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnCatchupCompletedEvent += Refresh;

        if (TurnTimerManager.I != null) TurnTimerManager.I.OnTimerTick += HandleTimerTick;
    }

    public void Dispose()
    {
        session.OnKittyChanged -= Refresh;
        session.OnKittyDiscarded -= HandleKittyDiscarded;
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnCatchupCompletedEvent -= Refresh;

        if (TurnTimerManager.I != null) TurnTimerManager.I.OnTimerTick -= HandleTimerTick;
    }

    private void HandlePhaseChanged(GamePhase phase) => Refresh();

    private void HandleKittyDiscarded(int hakemIndex)
    {
        if (ui.dealAnimator != null)
        {
            ui.dealAnimator.ReorderHand(
                hakemIndex,
                new List<Card>(session.Players[hakemIndex].Hand),
                session.IsCatchingUp);
        }

        Refresh();
    }

    private void Refresh()
    {
        bool isLocalTurn = session.IsLocalKittyTurn;
        bool isWaiting = session.IsKittyExchangeOpen &&
                         !session.IsCatchingUp &&
                         session.HakemIndex != session.MyPlayerIndex;

        if (ui.shelemKittyWaitingPanel != null)
        {
            ui.shelemKittyWaitingPanel.SetActive(isWaiting);
            if (isWaiting)
            {
                if (ui.shelemKittyWaitingText != null)
                {
                    ui.shelemKittyWaitingText.text = $"{ui.GetPlayerNickname(session.HakemIndex)} در حال کنار گذاشتن کارت است";
                }

                ui.shelemKittyWaitingPanel.transform.SetAsLastSibling();
            }
        }

        if (ui.shelemKittyPanel == null)
        {
            if (isLocalTurn) Debug.LogError("[ShelemKittyUILogic] shelemKittyPanel is not assigned on HokmUIManager.");
            return;
        }

        if (!isLocalTurn)
        {
            selectedCardIds.Clear();
            ui.shelemKittyPanel.SetActive(false);
            return;
        }

        ShowHand();
        ui.shelemKittyPanel.transform.SetAsLastSibling();
        ui.shelemKittyPanel.SetActive(true);
    }

    private void ShowHand()
    {
        shownCards.Clear();
        shownCards.AddRange(session.Players[session.MyPlayerIndex].Hand);

        Button[] buttons = ui.shelemKittyCardButtons;
        if (buttons == null) return;

        if (shownCards.Count > buttons.Length)
        {
            Debug.LogError($"[ShelemKittyUILogic] {buttons.Length} card buttons cannot show {shownCards.Count} cards.");
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;

            bool hasCard = i < shownCards.Count;
            buttons[i].gameObject.SetActive(hasCard);

            if (hasCard && ui.cardSpriteData != null)
            {
                ((Image)buttons[i].targetGraphic).sprite = ui.cardSpriteData.Get(shownCards[i]);
            }
        }

        UpdateSelectionVisuals();
    }

    private void HandleCardClicked(int buttonIndex)
    {
        if (!session.IsLocalKittyTurn || buttonIndex >= shownCards.Count) return;

        int cardId = shownCards[buttonIndex].Id;

        if (!selectedCardIds.Remove(cardId) && selectedCardIds.Count < session.KittySize)
        {
            selectedCardIds.Add(cardId);
        }

        UpdateSelectionVisuals();
    }

    private void HandleConfirmClicked()
    {
        if (selectedCardIds.Count != session.KittySize) return;

        session.RequestDiscardKitty(shownCards.FindAll(card => selectedCardIds.Contains(card.Id)));
    }

    private void UpdateSelectionVisuals()
    {
        Button[] buttons = ui.shelemKittyCardButtons;

        for (int i = 0; i < buttons.Length && i < shownCards.Count; i++)
        {
            if (buttons[i] == null) continue;

            bool isSelected = selectedCardIds.Contains(shownCards[i].Id);
            buttons[i].targetGraphic.color = isSelected ? SelectedColor : Color.white;
            ((RectTransform)buttons[i].transform).anchoredPosition =
                restPositions[i] + (isSelected ? Vector2.up * SelectedRise : Vector2.zero);
        }

        if (ui.btnShelemKittyConfirm != null)
        {
            ui.btnShelemKittyConfirm.interactable = selectedCardIds.Count == session.KittySize;
        }
    }

    private void HandleTimerTick(float remaining, float total)
    {
        if (ui.shelemKittyTimerText == null || ui.shelemKittyPanel == null || !ui.shelemKittyPanel.activeInHierarchy) return;
        if (TurnTimerManager.I == null || TurnTimerManager.I.ActiveTimerType != TimerType.ExchangingKitty) return;

        ui.shelemKittyTimerText.text = Mathf.CeilToInt(remaining).ToString();
    }
}
