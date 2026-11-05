using System.Collections.Generic;
using Hokm;

/// <summary>
/// A tutorial round played in the real game scene. Player indexes: 0 = the player,
/// 1 and 3 = opponents, 2 = partner; play goes 0 -> 1 -> 2 -> 3.
/// The first tricks are scripted for every seat; after them the player plays freely against
/// the real bots, with a hand strong enough to win.
/// </summary>
public class TutorialScript
{
    public readonly string modeName;

    /// <summary>The Hakem of a Hokm mode, or the dealer of a bidding mode.</summary>
    public int startIndex;

    /// <summary>Full hands in deal order; the first cards dealt are the first in the list.</summary>
    public readonly List<Card>[] hands = new List<Card>[4];
    public readonly List<Card> kitty = new List<Card>();

    public readonly List<string> intro = new List<string>();

    public readonly List<KeyValuePair<int, int>> bids = new List<KeyValuePair<int, int>>();
    public string bidHint;
    public string afterBidding;

    public readonly List<Card> discards = new List<Card>();
    public string discardHint;
    public string afterDiscard;

    public readonly List<string> beforeTrump = new List<string>();
    public Suit trump;
    public string trumpHint;
    public string afterTrump;

    public readonly List<Card> stars = new List<Card>();
    public Card bomb;
    public int goldenTrick;

    public readonly List<Card> flameCards = new List<Card>();
    public string flameText;

    public readonly List<TutorialTrick> tricks = new List<TutorialTrick>();
    public string freePlayText;
    public string winText;

    public TutorialScript(string modeName)
    {
        this.modeName = modeName;
        for (int i = 0; i < 4; i++) hands[i] = new List<Card>();
    }

    // ---------- Builder helpers ----------

    public TutorialScript Start(int index)
    {
        startIndex = index;
        return this;
    }

    public TutorialScript Hand(int index, string cards)
    {
        hands[index].AddRange(Cards(cards));
        return this;
    }

    public TutorialScript Kitty(string cards)
    {
        kitty.AddRange(Cards(cards));
        return this;
    }

    public TutorialScript Intro(params string[] lines)
    {
        intro.AddRange(lines);
        return this;
    }

    /// <summary>Bids in auction order. A bid of 0 is a pass; the player's own bids are forced.</summary>
    public TutorialScript Bids(string hint, string after, params int[] indexAndBid)
    {
        for (int i = 0; i + 1 < indexAndBid.Length; i += 2)
        {
            bids.Add(new KeyValuePair<int, int>(indexAndBid[i], indexAndBid[i + 1]));
        }

        bidHint = hint;
        afterBidding = after;
        return this;
    }

    public TutorialScript Discard(string cards, string hint, string after)
    {
        discards.AddRange(Cards(cards));
        discardHint = hint;
        afterDiscard = after;
        return this;
    }

    public TutorialScript Trump(Suit suit, string hint, string after = null, params string[] before)
    {
        trump = suit;
        trumpHint = hint;
        afterTrump = after;
        beforeTrump.AddRange(before);
        return this;
    }

    public TutorialScript Treasure(string starCards, string bombCard, int golden)
    {
        stars.AddRange(Cards(starCards));
        bomb = Cards(bombCard)[0];
        goldenTrick = golden;
        return this;
    }

    public TutorialScript Flame(string cards, string text)
    {
        flameCards.AddRange(Cards(cards));
        flameText = text;
        return this;
    }

    /// <summary>A scripted trick; cards are given by player index 0, 1, 2, 3.</summary>
    public TutorialScript Trick(string card0, string card1, string card2, string card3,
        string hint, string after = null, string before = null)
    {
        tricks.Add(new TutorialTrick
        {
            cards = new[] { Cards(card0)[0], Cards(card1)[0], Cards(card2)[0], Cards(card3)[0] },
            hint = hint,
            after = after,
            before = before,
        });
        return this;
    }

    public TutorialScript FreePlay(string text)
    {
        freePlayText = text;
        return this;
    }

    public TutorialScript Win(string text)
    {
        winText = text;
        return this;
    }

    /// <summary>Parses "AS KH 10D 2C" into cards.</summary>
    public static List<Card> Cards(string text)
    {
        var result = new List<Card>();
        foreach (string token in text.Split(' '))
        {
            if (token.Length < 2) continue;

            string rankText = token.Substring(0, token.Length - 1);
            Rank rank;
            switch (rankText)
            {
                case "A": rank = Rank.Ace; break;
                case "K": rank = Rank.King; break;
                case "Q": rank = Rank.Queen; break;
                case "J": rank = Rank.Jack; break;
                default: rank = (Rank)int.Parse(rankText); break;
            }

            Suit suit;
            switch (token[token.Length - 1])
            {
                case 'S': suit = Suit.Spades; break;
                case 'H': suit = Suit.Hearts; break;
                case 'D': suit = Suit.Diamonds; break;
                default: suit = Suit.Clubs; break;
            }

            result.Add(Card.FromId(new Card(suit, rank).Id));
        }

        return result;
    }
}

public class TutorialTrick
{
    public Card[] cards;
    public string hint;
    public string after;
    public string before;
}
