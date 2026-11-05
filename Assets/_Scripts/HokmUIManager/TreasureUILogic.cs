using System.Collections.Generic;
using Hokm;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Treasure panel: the special cards still in play, the golden trick and the round points.
/// Also outlines special cards in the local hand and announces them when they are played.
/// </summary>
public class TreasureUILogic
{
    private static readonly Color StarColor = new Color(1f, 0.82f, 0.2f, 1f);
    private static readonly Color BombColor = new Color(0.9f, 0.15f, 0.15f, 1f);
    private static readonly Vector2 OutlineSize = new Vector2(6f, -6f);

    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;

    public TreasureUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    private TreasureRules Rules => session.Rules as TreasureRules;

    public void Initialize()
    {
        if (ui.treasurePanel != null) ui.treasurePanel.SetActive(false);

        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnCardPlayed += HandleCardPlayed;
        session.OnTrickWon += HandleTrickWon;
        session.OnDealAllDone += RefreshAll;
        session.OnCatchupCompletedEvent += RefreshAll;
    }

    public void Dispose()
    {
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnCardPlayed -= HandleCardPlayed;
        session.OnTrickWon -= HandleTrickWon;
        session.OnDealAllDone -= RefreshAll;
        session.OnCatchupCompletedEvent -= RefreshAll;
    }

    private void HandlePhaseChanged(GamePhase phase) => RefreshPanel();

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        TreasureRules rules = Rules;
        if (rules == null) return;

        RefreshPanel();

        if (session.IsCatchingUp) return;

        if (rules.IsStar(card)) ui.ShowBidToast(ui.GetPlayerNickname(playerIndex), "کارت ستاره!");
        else if (rules.IsBomb(card)) ui.ShowBidToast(ui.GetPlayerNickname(playerIndex), "کارت بمب!");
    }

    private void HandleTrickWon(int winnerIndex, int team0Tricks, int team1Tricks)
    {
        TreasureRules rules = Rules;
        if (rules == null) return;

        RefreshPanel();

        // The session has already counted this trick.
        if (!session.IsCatchingUp && session.TrickNumber == rules.GoldenTrick)
        {
            ui.ShowBidToast(ui.GetPlayerNickname(winnerIndex), "دست طلایی را برد!");
        }
    }

    private void RefreshAll()
    {
        RefreshPanel();
        RefreshCardMarks();
    }

    private void RefreshPanel()
    {
        if (ui.treasurePanel == null) return;

        TreasureRules rules = Rules;
        bool isVisible = rules != null &&
                         session.CurrentPhase != GamePhase.WaitingForPlayers &&
                         session.CurrentPhase != GamePhase.MatchOver;

        ui.treasurePanel.SetActive(isVisible);
        if (!isVisible || ui.treasureText == null) return;

        var parts = new List<string>();

        List<string> stars = new List<string>();
        foreach (Card card in rules.StarCards)
        {
            if (!session.IsCardPlayed(card)) stars.Add(GetCardName(card));
        }

        if (stars.Count > 0) parts.Add("ستاره: " + string.Join("، ", stars));

        if (rules.BombCard != null && !session.IsCardPlayed(rules.BombCard))
        {
            parts.Add("بمب: " + GetCardName(rules.BombCard));
        }

        if (rules.GoldenTrick > session.TrickNumber)
        {
            parts.Add("دست طلایی: " + rules.GoldenTrick);
        }

        bool isMyTeamZero = session.MyPlayerIndex % 2 == 0;
        int myPoints = isMyTeamZero ? session.Team0RoundPoints : session.Team1RoundPoints;
        int opponentPoints = isMyTeamZero ? session.Team1RoundPoints : session.Team0RoundPoints;
        parts.Add($"ما: {myPoints}   حریف: {opponentPoints}");

        ui.treasureText.text = string.Join("   |   ", parts);
    }

    private void RefreshCardMarks()
    {
        TreasureRules rules = Rules;
        if (rules == null || ui.dealAnimator == null || session.MyPlayerIndex < 0) return;

        foreach (CardView card in ui.dealAnimator.GetHand(session.MyPlayerIndex))
        {
            if (card == null || card.Card == null) continue;

            bool isStar = rules.IsStar(card.Card);
            bool isBomb = rules.IsBomb(card.Card);
            Outline outline = card.GetComponent<Outline>();

            if (outline == null)
            {
                if (!isStar && !isBomb) continue;

                outline = card.gameObject.AddComponent<Outline>();
                outline.effectDistance = OutlineSize;
            }

            outline.effectColor = isBomb ? BombColor : StarColor;
            outline.enabled = isStar || isBomb;
        }
    }

    private static string GetCardName(Card card)
    {
        return $"{GetRankName(card.Rank)} {GetSuitName(card.Suit)}";
    }

    private static string GetRankName(Rank rank)
    {
        switch (rank)
        {
            case Rank.Ace: return "آس";
            case Rank.King: return "شاه";
            case Rank.Queen: return "بی‌بی";
            case Rank.Jack: return "سرباز";
            default: return ((int)rank).ToString();
        }
    }

    private static string GetSuitName(Suit suit)
    {
        switch (suit)
        {
            case Suit.Spades: return "پیک";
            case Suit.Hearts: return "دل";
            case Suit.Diamonds: return "خشت";
            default: return "گشنیز";
        }
    }
}
