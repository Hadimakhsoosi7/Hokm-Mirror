using System.Collections.Generic;
using Hokm;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reverse World presentation: reveals a blind Hakem's cards once trump is chosen and marks
/// flame cards. Modes without these rules never reach the visible parts of this class.
/// </summary>
public class UpsideUILogic
{
    private static readonly Color FlameColor = new Color(1f, 0.48f, 0.1f, 1f);
    private static readonly Vector2 FlameOutlineSize = new Vector2(6f, -6f);

    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;

    public UpsideUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        session.OnHakemMustChooseTrump += HandleHakemMustChooseTrump;
        session.OnTrumpChosen += HandleTrumpChosen;
        session.OnBonusCardsGranted += HandleBonusCardsGranted;
        session.OnCardPlayed += HandleCardPlayed;
        session.OnDealAllDone += RefreshFlameMarks;
        session.OnCatchupCompletedEvent += RefreshFlameMarks;
    }

    public void Dispose()
    {
        session.OnHakemMustChooseTrump -= HandleHakemMustChooseTrump;
        session.OnTrumpChosen -= HandleTrumpChosen;
        session.OnBonusCardsGranted -= HandleBonusCardsGranted;
        session.OnCardPlayed -= HandleCardPlayed;
        session.OnDealAllDone -= RefreshFlameMarks;
        session.OnCatchupCompletedEvent -= RefreshFlameMarks;
    }

    private void HandleHakemMustChooseTrump(int hakemIndex, List<Card> cards)
    {
        if (!session.HidesCardsUntilTrump || session.IsCatchingUp) return;
        if (hakemIndex != session.MyPlayerIndex) return;

        ui.ShowBidToast("حاکم کور", "بدون دیدن کارت‌هایت حکم کن");
    }

    private void HandleTrumpChosen(Suit suit)
    {
        if (!session.HidesCardsUntilTrump || ui.dealAnimator == null) return;
        if (session.HakemIndex != session.MyPlayerIndex) return;

        foreach (CardView card in ui.dealAnimator.GetHand(session.MyPlayerIndex))
        {
            if (card != null) card.SetFaceUp(true);
        }
    }

    private void HandleBonusCardsGranted(List<Card> cards)
    {
        RefreshFlameMarks();

        if (session.IsCatchingUp) return;

        foreach (Card card in cards)
        {
            if (session.Players[session.MyPlayerIndex].HasCard(card))
            {
                ui.ShowBidToast("کارت شعله", "یک کارتت قوی‌ترین کارت خالش شد");
                return;
            }
        }
    }

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        if (session.IsCatchingUp || !session.IsBonusCard(card)) return;

        ui.ShowBidToast(ui.GetPlayerNickname(playerIndex), "کارت شعله!");
    }

    private void RefreshFlameMarks()
    {
        // Other modes use the same outline for their own marks.
        if (!(session.Rules is UpsideRules)) return;
        if (ui.dealAnimator == null || session.MyPlayerIndex < 0) return;

        foreach (CardView card in ui.dealAnimator.GetHand(session.MyPlayerIndex))
        {
            if (card == null || card.Card == null) continue;

            bool isFlame = session.IsBonusCard(card.Card);
            Outline outline = card.GetComponent<Outline>();

            if (outline == null)
            {
                if (!isFlame) continue;

                outline = card.gameObject.AddComponent<Outline>();
                outline.effectColor = FlameColor;
                outline.effectDistance = FlameOutlineSize;
            }

            outline.enabled = isFlame;
        }
    }
}
