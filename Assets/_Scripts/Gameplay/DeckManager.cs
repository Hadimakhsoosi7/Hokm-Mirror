using System;
using System.Collections.Generic;
using CardGame.Core;

public class DeckManager
{
    private List<CardData> deck = new List<CardData>();

    public delegate int NetworkRandom(int min, int max);

    public void CreateAndShuffle(NetworkRandom randomFunc)
    {
        deck.Clear();
        for (byte i = 0; i < 52; i++)
        {
            deck.Add(new CardData(i));
        }

        // Fisher-Yates shuffle algorithm
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int randomIndex = randomFunc(0, i + 1);
            CardData temp = deck[i];
            deck[i] = deck[randomIndex];
            deck[randomIndex] = temp;
        }
    }

    public bool IsEmpty()
    {
        return deck.Count == 0;
    }

    public CardData DrawCard()
    {
        if (deck.Count == 0)
        {
            throw new InvalidOperationException("Deck is empty.");
        }

        // Optimized O(1) drawing by removing from the end of the list
        int lastIndex = deck.Count - 1;
        CardData card = deck[lastIndex];
        deck.RemoveAt(lastIndex);

        return card;
    }
}
